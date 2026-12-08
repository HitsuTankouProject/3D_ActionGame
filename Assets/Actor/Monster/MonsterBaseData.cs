using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


public enum MonsterBattleActionType { None, Doge, NormalAttack, ActiveSkill }
[System.Serializable]
public struct MonsterBattleActionDetail
{
    public MonsterBattleActionType monsterBattleActionType;
    // max distance
    [Min(0.01f)] public float battleActionDistance;

    [Range(1.0f, 50f)] public float battleActionWeight;
    // is action can be allow to use
    public bool canBattleActionUse;

}



[CreateAssetMenu(fileName = "NewActorBasicStatus", menuName = "Game/Monster Base Data")]
public class MonsterBaseData : ActorBasicStatus
{
    [Header("Patrol")]
    [Min(0.01f)]
    public float patrolTrackDeltaTime = 1.0f;

    [Min(0.01f)]
    public float patrolCharacterSearchTime = 0.5f;

    [Min(0.01f)]
    public float maxPatrolCharacterSearchTime = 1.0f;

    [Header("Tracking")]
    /// <summary>
    /// 追跡対象を見失った後、
    /// 巡回状態へ戻るまでの待機時間。
    /// </summary>
    [Range(0.1f, 2.0f)] public float lostTrackingWaitSeconds;
    /// <summary>
    /// 次の行動を決定するまでの思考時間。
    /// </summary>
    [Range(0.1f, 1.0f)] public float actionThinkingSeconds;

    [Header("Normal Attack")]
    [Min(0.02f)] public float maxNormalAttackDistance;
    [Min(0.01f)] public float minNormalAttackDistance;

    [Range(1.0f, 50f)] public float normalAttackWeight;
    public List<MonsterBattleActionDetail> allNormalAttackDetails;

    /// <summary>
    /// 指定された距離で使用可能な通常攻撃のインデックスを取得する。
    /// </summary>
    /// <param name="distance">ターゲットまでの距離。</param>
    /// <returns>使用可能な通常攻撃のインデックス配列。</returns>
    public int[] GetAvailableNormalAttackIndices(float distance)
    {
        List<int> resultList = new List<int>();

        for (int i = 0; i < allNormalAttackDetails.Count; i++)
        {
            if (!allNormalAttackDetails[i].canBattleActionUse || distance > allNormalAttackDetails[i].battleActionDistance) continue;
            resultList.Add(i);
        }

        return resultList.ToArray();
    }

    [Header("Skill Attack")]

    [Min(0.02f)] public float skillAttackDistance;
    //[Min(0.02f)] public float maxSkillAttackDistance;
    //[Min(0.01f)] public float minSkillAttackDistance;

    [Range(1.0f, 50f)] public float skillAttackWeight;
    public MonsterBattleActionDetail skillAttackDetail;

    //public int[] GetAvailableSkillAttackIndices(float distance)
    //{
    //    List<int> resultList = new List<int>();

    //    for (int i = 0; i < allSkillAttackDetails.Count; i++)
    //    {
    //        if (!allSkillAttackDetails[i].canBattleActionUse || distance > allSkillAttackDetails[i].battleActionDistance) continue;
    //        resultList.Add(i);
    //    }

    //    return resultList.ToArray();
    //}

    [Header("Dodge")]
    [Range(1.0f, 50f)] public float dodgeWeight;

    [Header("Think")]
    [Range(1.0f, 50f)] public float thinkWeight;



    public override void OnValidate()
    {
        base.OnValidate();

        float normalAttackMax = 0.0f;
        float normalAttackMin = float.MaxValue;

        // 使用可能な通常攻撃の最大・最小距離を取得する。
        if (allNormalAttackDetails != null)
        {
            foreach (MonsterBattleActionDetail attackDetail
                     in allNormalAttackDetails)
            {
                if (!attackDetail.canBattleActionUse) continue;

                normalAttackMax = Mathf.Max(
                    normalAttackMax,
                    attackDetail.battleActionDistance
                );

                normalAttackMin = Mathf.Min(
                    normalAttackMin,
                    attackDetail.battleActionDistance
                );
            }
        }

        // 通常攻撃距離を更新する。
        maxNormalAttackDistance = normalAttackMax;

        minNormalAttackDistance =
            normalAttackMin == float.MaxValue
            ? 0.0f
            : normalAttackMin;

        // スキル攻撃距離を更新する。
        skillAttackDistance = skillAttackDetail.canBattleActionUse
            ? skillAttackDetail.battleActionDistance
            : 0.0f;

        float maxSkillAttackDistance = skillAttackDistance * 1.1f;

        // 追跡距離が最大攻撃距離を下回らないようにする。
        actorTrackDistance = Mathf.Max(
            actorTrackDistance,
            maxNormalAttackDistance,
            maxSkillAttackDistance
        );
    }

}
