using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// アクターのレベルや各ステータスのレベル情報を保持する構造体。
/// </summary>
[System.Serializable]
public struct Status
{
    public int Lv;
    public int LevelPoint;
    public int HpLv;
    public int DefLv;
    public int AtkLv;
    public int PassiveLv;
    public int ActiveLv;
    public int UltLv;

    /// <summary>
    /// 各ステータスの初期値を設定する。
    /// 値はそれぞれ有効範囲内に制限される。
    /// </summary>
    /// <param name="level">キャラクターレベル。</param>
    /// <param name="levelPoint">使用可能なレベルポイント。</param>
    /// <param name="hpLv">HPのレベル。</param>
    /// <param name="defLv">防御力のレベル。</param>
    /// <param name="atkLv">攻撃力のレベル。</param>
    /// <param name="passiveLv">パッシブスキルのレベル。</param>
    /// <param name="activeLv">アクティブスキルのレベル。</param>
    /// <param name="ultLv">アルティメットスキルのレベル。</param>
    public Status(
        int level,
        int levelPoint,
        int hpLv, int defLv,
        int atkLv, int passiveLv,
        int activeLv, int ultLv)
    {

        this.Lv = Mathf.Clamp(level, 1, 99);
        this.LevelPoint = Mathf.Clamp(levelPoint, 0, 99); ;
        this.HpLv = Mathf.Clamp(hpLv, 1, 99); ;
        this.DefLv = Mathf.Clamp(defLv, 1, 99); ;
        this.AtkLv = Mathf.Clamp(atkLv, 1, 99); ;
        this.PassiveLv = Mathf.Clamp(passiveLv, 1, 99); ;
        this.ActiveLv = Mathf.Clamp(activeLv, 1, 99); ;
        this.UltLv = Mathf.Clamp(ultLv, 1, 99); ;
    }
    /// <summary>
    /// 現在のすべてのステータス情報を文字列として取得する。
    /// </summary>
    /// <returns>各ステータスの値をまとめた文字列。</returns>
    public string AllStatus() =>
        $" Lv: {Lv}, LevelPoint: {LevelPoint} \n HpLv: {HpLv}, DefLv: {DefLv}\n" +
        $"AtkLv: {AtkLv}, PassiveLv: {PassiveLv}\n ActiveLv: {ActiveLv}, UltLv: {UltLv}";


}

/// <summary>
/// 特定レベルにおけるステータス倍率を保持する構造体。
/// ステータスのレベル補正を計算するための基準値として使用する。
/// </summary>
[System.Serializable]
public struct LevelScalePair
{
    /// <summary>倍率が設定される基準レベル。</summary>
    [Range(1, 99)] public int level;
    /// <summary>基準レベルにおけるステータス倍率。</summary>
    [Range(1f, 3f)] public float scale;


    /// <summary>
    /// ステータス補正に使用する基準値を生成します。
    /// </summary>
    /// <param name="level">基準となるレベル。</param>
    /// <param name="scale">基準レベルにおけるステータス倍率。</param>
    public LevelScalePair(int level, float scale)
    {
        this.level = level;
        this.scale = scale;
    }
    public static bool operator ==(LevelScalePair a, LevelScalePair b)
        => a.level.Equals(b.level) && a.scale.Equals(b.scale);
    public static bool operator !=(LevelScalePair a, LevelScalePair b)
        => !a.level.Equals(b.level) || !a.scale.Equals(b.scale);

    public static bool operator >(LevelScalePair a, LevelScalePair b)
        => a.level > b.level && a.scale > b.scale;
    public static bool operator <(LevelScalePair a, LevelScalePair b)
        => a.level < b.level && a.scale < b.scale;

    public override int GetHashCode() => HashCode.Combine(level, scale);

    public override bool Equals(object obj)
    {
        if (obj is LevelScalePair other)
        {
            return Equals(level, other.level) && Equals(scale, other.scale);
        }
        return false;
    }
}

[System.Serializable]

/// <summary>
/// アクターの基本ステータスと、
/// レベルに応じたステータス補正倍率を管理するScriptableObject。
/// </summary>
[CreateAssetMenu(fileName = "NewActorBasicStatus", menuName = "Game/Actor Basic Status")]
public abstract class ActorBasicStatus : ScriptableObject
{
    /// <summary>
    /// 現在のアクターのステータス情報。
    /// </summary>
    public Status status { get; private set; } = new();

    /// <summary>
    /// アクターの基本移動速度。
    /// </summary>
    [Range(1.0f, 10.0f)] public float actorMoveSpeed;

    [Min(0.1f)] public float actorTrackDistance;

    /// <summary>
    /// アクターの基本HP。
    /// </summary>
    [Range(1, 10000)] public int actorBasicHp;
    /// <summary>
    /// アクターの基本攻撃力。
    /// </summary>
    [Range(1, 10000)] public int actorBasicAtk;
    /// <summary>
    /// アクターの基本防御力。
    /// </summary>
    [Range(1, 10000)] public int actorBasicDef;
    /// <summary>
    /// アクターが設定可能な最小防御倍率。
    /// </summary>
    [Range(0.1f, 0.9f)] public float actorMinDefScale;

    [Range(1, 1000)] public int actorMaxPoise;
    [Range(0.0f, 1.0f)] public float actorPoiseResistance;
    [Range(0.0f, 300.0f)] public float actorPoiseRecoveryPerSecond;

    /// <summary>
    /// レベルごとのステータス補正倍率を設定する基準データ。
    /// </summary>
    public List<LevelScalePair> allLevelScalePairs = new();
    /// <summary>
    /// Inspector上で値が変更された際に、
    /// levelとscaleが前の要素より大きくなるように値を補正する。
    /// </summary>

    /// <summary>
    /// 指定されたレベルを挟む2つのレベル補正データを取得する。
    /// </summary>
    /// <param name="level">検索対象のレベル。</param>
    /// <param name="before">対象レベル以下の補正データ。</param>
    /// <param name="after">対象レベル以上の補正データ。</param>
    /// <returns>対象となる範囲を取得できた場合はtrue。</returns>
    private bool TryGetLevelScaleRange(int level, out LevelScalePair before, out LevelScalePair after)
    {
        before = default;
        after = default;
        // 補間には最低2つのレベル補正データが必要
        if (allLevelScalePairs == null || allLevelScalePairs.Count <= 1)
        {
            Debug.LogError("LevelScalePair list is null or empty or Count less then 2.");
            return false;
        }
        // リストの最小レベルと最大レベルを取得する。
        before = allLevelScalePairs[0];
        after = allLevelScalePairs[allLevelScalePairs.Count - 1];
        // 指定されたレベルが補正データの範囲外の場合は計算できない。
        if (level > after.level || level < before.level)
        {
            Debug.LogError($"Level is out off range, Level : {level}");
            return false;
        }
        // 指定されたレベルを挟む2つの補正データを検索する。
        for (int i = 0, j = i + 1; i < allLevelScalePairs.Count - 1 && j < allLevelScalePairs.Count; i++, j++)
        {
            before = allLevelScalePairs[i];
            after = allLevelScalePairs[j];

            if (level >= before.level && level <= after.level) return true;
        }
        // 通常はここまで到達しない。
        Debug.LogError($"How???, Level : {level}");
        return false;


    }

    /// <summary>
    /// 基本ステータスとステータスレベルから、
    /// レベル補正後の最終ステータス値を計算する。
    /// </summary>
    /// <param name="status_init">ステータスの基本値。</param>
    /// <param name="status_lv">計算対象となるステータスレベル。</param>
    /// <returns>レベル補正後の最終ステータス値。</returns>
    private int FinalStatus(int status_init, int status_lv)
    {
        if (!TryGetLevelScaleRange(status_lv, out LevelScalePair before, out LevelScalePair after))
        {
            return 0;
        }
        // before～afterの間で、現在のレベルがどの位置にあるかを0～1で取得する。
        float interpolationRate = Mathf.InverseLerp(before.level, after.level, status_lv);
        // レベルの位置に応じて補正倍率を線形補間する。
        float scale = Mathf.Lerp(before.scale, after.scale, interpolationRate);
        // 基本ステータスに補正倍率を適用して最終値を求める。
        return Mathf.RoundToInt(status_init * scale);
    }

    /// <summary>
    /// 現在のHPレベルから最終HP値を取得する。
    /// </summary>
    public int FinalHpIndex() => FinalStatus(actorBasicHp, status.HpLv);
    /// <summary>
    /// 現在の攻撃力レベルから最終攻撃力を取得する。
    /// </summary>
    public int FinalAtkIndex() => FinalStatus(actorBasicAtk, status.AtkLv);
    /// <summary>
    /// 現在の防御力レベルから最終防御力を取得する。
    /// </summary>
    public int FinalDefIndex() => FinalStatus(actorBasicDef, status.DefLv);

    // これから使う予定
    //public int FinalPassiveIndex(int passive_init) => FinalStatus(passive_init, status.PassiveLv);
    //public int FinalActiveIndex(int active_init) => FinalStatus(active_init, status.ActiveLv);
    //public int FinalUltIndex(int ult_init) => FinalStatus(ult_init, status.UltLv);

    /// <summary>
    /// アクターのステータス情報を初期化する。
    /// </summary>
    /// <param name="targetStatus">設定するステータス情報。</param>
    public void StatusInit(Status targetStatus) => status = targetStatus;

    public virtual void OnValidate()
    {
        // 前の倍率との差として最低限必要な増加量。
        const float minimumScaleIncrease = 0.01f;

        for (int i = 0; i < allLevelScalePairs.Count; i++)
        {
            LevelScalePair current = allLevelScalePairs[i];
            // 最初の要素はレベル1以上、
            // それ以降は前の要素より1以上大きいレベルにする。
            int minimumLevel = i == 0 ? 1 : allLevelScalePairs[i - 1].level + 1;
            // 最初の倍率は1.0以上、
            // それ以降は前の倍率より最低0.01大きくする。
            float minimumScale = i == 0 ? 1f : allLevelScalePairs[i - 1].scale + minimumScaleIncrease;
            // 設定可能な最大値を超えた場合、
            // これ以上正しい昇順データを作成できないため処理を終了する。
            if (minimumLevel > 99 || minimumScale > 3f)
            {
                Debug.LogWarning($"LevelScalePairの第{i}項は、増加条件と範囲制限を同時に満たせません。項目数を減らすか、前の項目の値を小さくしてください。", this);
                return;
            }
            // levelとscaleを有効範囲内に制限する。
            current.level = Mathf.Clamp(current.level, minimumLevel, 99);
            current.scale = Mathf.Clamp(current.scale, minimumScale, 3f);
            // 変更した値をリストへ戻す。
            allLevelScalePairs[i] = current;
        }
    }
}