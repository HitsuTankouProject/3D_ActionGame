using Unity.VisualScripting;
using UnityEngine;

[System.Serializable]
public struct ColorLevelTexturePair
{
    [Range(0.1f, 1.0f)] public float fullHpScale;
    public Texture2D lostColorLevelTexture;
}

[CreateAssetMenu(fileName = "NewActorBasicStatus", menuName = "Game/Character Base Data")]
public class CharacterBaseData : ActorBasicStatus
{
    public ColorLevelTexturePair[] colorLevelTexturePairs;

    public bool TryGetMaxHpScale(int lostColorLevel, out float maxHpScale)
    {
        maxHpScale = -1.0f;
        if (lostColorLevel == 0)
        {
            maxHpScale = 1.0f;
            return true;
        }

        int pairIndex = lostColorLevel - 1;

        if (colorLevelTexturePairs == null || pairIndex < 0 || pairIndex >= colorLevelTexturePairs.Length)
            return false;

        maxHpScale = colorLevelTexturePairs[pairIndex].fullHpScale;


        return maxHpScale > 0.0f && maxHpScale <= 1.0f;
    }
    public bool TryGetTexture2D(int lostColorLevel, out Texture2D texture2D)
    {
        texture2D = null;
        if (lostColorLevel == 0) texture2D = colorLevelTexturePairs[lostColorLevel].lostColorLevelTexture;
        else
        {
            int pairIndex = lostColorLevel - 1;
            if (colorLevelTexturePairs == null || pairIndex < 0 || pairIndex >= colorLevelTexturePairs.Length) return false;
            texture2D = colorLevelTexturePairs[pairIndex].lostColorLevelTexture;
        }

        return texture2D != null;
    }


    private void OnValidate()
    {
        if (colorLevelTexturePairs == null) return;

        const int requiredLevelCount = 3;

        if (colorLevelTexturePairs == null ||
            colorLevelTexturePairs.Length != requiredLevelCount)
        {
            System.Array.Resize(
                ref colorLevelTexturePairs, requiredLevelCount);
        }


        const float minimumScale = 0.1f;
        const float minimumScaleDecrease = 0.01f;
        const int maximumPairCount = 90;

        if (colorLevelTexturePairs.Length > maximumPairCount)
        {
            Debug.LogWarning("失色等級最多設定90項。", this);
            return;
        }

        float previousScale = 1.0f; // Lv0

        for (int i = 0; i < colorLevelTexturePairs.Length; i++)
        {
            ColorLevelTexturePair pair = colorLevelTexturePairs[i];

            // 為後面的等級預留下降空間。
            int remainingCount = colorLevelTexturePairs.Length - i - 1;
            float lowerLimit =
                minimumScale + remainingCount * minimumScaleDecrease;

            float upperLimit = previousScale - minimumScaleDecrease;

            pair.fullHpScale = Mathf.Clamp(
                pair.fullHpScale, lowerLimit, upperLimit);

            colorLevelTexturePairs[i] = pair;
            previousScale = pair.fullHpScale;
        }
    }

}
