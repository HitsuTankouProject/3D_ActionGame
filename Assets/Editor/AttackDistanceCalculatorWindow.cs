using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class AttackDistanceCalculatorWindow : EditorWindow
{
    private GameObject monsterPrefab;
    private AnimationClip animationClip;
    private int colliderIndex;
    private int startFrame, endFrame;
    private int sampleRate = 120;
    private float safetyMultiplier = 0.9f;
    private Vector2 scroll;
    private string result;

    [MenuItem("Tools/Combat/Attack Distance Calculator")]
    private static void Open() => GetWindow<AttackDistanceCalculatorWindow>("Attack Distance");

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUI.BeginChangeCheck();
        monsterPrefab = (GameObject)EditorGUILayout.ObjectField("Monster Prefab", monsterPrefab, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck()) { colliderIndex = 0; result = null; }
        EditorGUI.BeginChangeCheck();
        animationClip = (AnimationClip)EditorGUILayout.ObjectField("Animation Clip", animationClip, typeof(AnimationClip), false);
        if (EditorGUI.EndChangeCheck()) { startFrame = 0; endFrame = animationClip ? Mathf.CeilToInt(animationClip.length * animationClip.frameRate) : 0; result = null; }
        BoxCollider[] colliders = monsterPrefab ? monsterPrefab.GetComponentsInChildren<BoxCollider>(true) : Array.Empty<BoxCollider>();
        if (colliders.Length > 0)
        {
            string[] names = Array.ConvertAll(colliders, collider => AnimationUtility.CalculateTransformPath(collider.transform, monsterPrefab.transform) + " / BoxCollider #" + Array.IndexOf(colliders, collider));
            colliderIndex = EditorGUILayout.Popup("Weapon BoxCollider", Mathf.Clamp(colliderIndex, 0, colliders.Length - 1), names);
        }
        else EditorGUILayout.HelpBox("Select a prefab containing a BoxCollider.", MessageType.Info);
        float frameRate = animationClip ? animationClip.frameRate : 0f;
        int maxFrame = animationClip ? Mathf.CeilToInt(animationClip.length * frameRate) : 0;
        EditorGUILayout.LabelField("Animation Frame Rate", $"{frameRate:F2} FPS");
        EditorGUILayout.LabelField("Last Frame", maxFrame.ToString());
        EditorGUI.BeginChangeCheck();
        startFrame = Mathf.Clamp(EditorGUILayout.IntField("Start Frame", startFrame), 0, maxFrame);
        endFrame = Mathf.Clamp(EditorGUILayout.IntField("End Frame", endFrame), startFrame, maxFrame);
        if (EditorGUI.EndChangeCheck()) result = null;
        if (frameRate > 0f)
        {
            EditorGUILayout.LabelField("Hit Start Time", $"{Mathf.Min(startFrame / frameRate, animationClip.length):F3} sec");
            EditorGUILayout.LabelField("Hit End Time", $"{Mathf.Min(endFrame / frameRate, animationClip.length):F3} sec");
        }
        sampleRate = EditorGUILayout.IntSlider("Sample Rate (Hz)", sampleRate, 30, 240);
        safetyMultiplier = EditorGUILayout.Slider("Safety Multiplier", safetyMultiplier, 0.1f, 1f);
        EditorGUILayout.HelpBox("Samples the clip directly on a temporary prefab. Select the actual hit window manually. Animator transitions, gameplay movement and extracted root motion are not simulated.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!monsterPrefab || !animationClip || frameRate <= 0f || colliders.Length == 0 || EditorApplication.isPlayingOrWillChangePlaymode || AnimationMode.InAnimationMode()))
        {
            if (GUILayout.Button("Calculate Attack Distance")) Calculate();
        }
        if (!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result, MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private void Calculate()
    {
        Scene previewScene = default;
        GameObject instance = null;
        bool startedAnimationMode = false;
        try
        {
            // 元のPrefabを変更せず、プレビューシーンで計測する。
            previewScene = EditorSceneManager.NewPreviewScene();
            instance = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab, previewScene);
            if (!instance) throw new InvalidOperationException("Select a prefab asset.");
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            BoxCollider[] colliders = instance.GetComponentsInChildren<BoxCollider>(true);
            BoxCollider hitBox = colliders[colliderIndex];
            // Animatorのルートをアニメーションのサンプリング対象とする。
            Animator animator = instance.GetComponentInChildren<Animator>(true);
            GameObject animationRoot = animator ? animator.gameObject : instance;
            AnimationMode.StartAnimationMode();
            startedAnimationMode = true;
            Sample(animationRoot, 0f);
            Vector3 origin = instance.transform.position;
            Quaternion inverseRotation = Quaternion.Inverse(instance.transform.rotation);
            float radius = 0f, forward = 0f, backward = 0f, left = 0f, right = 0f;
            // フレーム番号をアニメーションの再生時間に変換する。
            float hitStart = Mathf.Min(startFrame / animationClip.frameRate, animationClip.length);
            float hitEnd = Mathf.Min(endFrame / animationClip.frameRate, animationClip.length);
            int sampleCount = Mathf.CeilToInt((hitEnd - hitStart) * sampleRate);
            for (int sampleIndex = 0; sampleIndex <= sampleCount; sampleIndex++)
            {
                float time = Mathf.Lerp(hitStart, hitEnd, sampleCount == 0 ? 0f : (float)sampleIndex / sampleCount);
                Sample(animationRoot, time);
                // BoxColliderの8頂点をワールド座標に変換する。
                Vector3 halfSize = hitBox.size * 0.5f;
                for (int cornerIndex = 0; cornerIndex < 8; cornerIndex++)
                {
                    Vector3 corner = hitBox.center + new Vector3(
                        (cornerIndex & 1) == 0 ? -halfSize.x : halfSize.x,
                        (cornerIndex & 2) == 0 ? -halfSize.y : halfSize.y,
                        (cornerIndex & 4) == 0 ? -halfSize.z : halfSize.z);
                    Vector3 point = inverseRotation * (hitBox.transform.TransformPoint(corner) - origin);
                    radius = Mathf.Max(radius, new Vector2(point.x, point.z).magnitude);
                    forward = Mathf.Max(forward, point.z);
                    backward = Mathf.Max(backward, -point.z);
                    left = Mathf.Max(left, -point.x);
                    right = Mathf.Max(right, point.x);
                }
            }
            result = $"Clip: {animationClip.name}\nFrames: {startFrame} - {endFrame}\nSamples: {sampleCount + 1}\nMaximum Radius: {radius:F3} m\nForward: {forward:F3} m\nBackward: {backward:F3} m\nLeft: {left:F3} m\nRight: {right:F3} m\nSuggested AI Distance: {forward * safetyMultiplier:F3} m";
            Debug.Log("[Attack Distance Calculator]\n" + result);
        }
        catch (Exception exception) { result = exception.Message; Debug.LogException(exception); }
        finally
        {
            if (startedAnimationMode) AnimationMode.StopAnimationMode();
            if (instance) DestroyImmediate(instance);
            if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }

    private void Sample(GameObject animationRoot, float time)
    {
        AnimationMode.BeginSampling();
        try { AnimationMode.SampleAnimationClip(animationRoot, animationClip, time); }
        finally { AnimationMode.EndSampling(); }
    }
}
