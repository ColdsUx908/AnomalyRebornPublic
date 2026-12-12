#if SPECIAL_CONTENTS
namespace Anomalies.Common;

public sealed partial class AnomalyPlayer
{
    #region 落日遗逢
    public int EventideReunion_DeathCooldown;
    public int EventideReunion_DeathProtection;
    // 当帧由生命果实际增加的整数上限，供本地生命条使用。
    public int EventideReunion_LifeBlessingBonus;
    // 本地到期检测，不参与网络快照；Buff 使用原版同步。
    public bool EventideReunion_LifeBlessingWasActive;
    public int EventideReunion_LifeCooldown;
    public byte EventideReunion_ResonanceMask;
    public int EventideReunion_ResonanceTime;

    // 落日遗逢的本地输入状态，不参与网络快照。
    public bool EventideReunion_RightWasDown;
    public int EventideReunion_SacrednessCooldown;
    public int EventideReunion_SamsaraCooldown;
    public int EventideReunion_StarCooldown;
    public int EventideReunion_SunCooldown;
    public int EventideReunion_SunFallProtection;
    #endregion

    #region 召唤物
    public bool Minion_VacuousBlack;
    #endregion

    #region 独立实例数据
    // 夜歌的操作状态由所属客户端维护，弹幕状态通过弹幕同步。
    internal int Serenade_ComboTime;
    internal bool Serenade_EnemyCombatEnabled = true;
    internal int Serenade_FirstReleaseLine;
    internal int Serenade_FirstReleaseResumeTicks;
    internal int Serenade_FlightTicks;
    internal int Serenade_FlyingIdentity;
    internal int Serenade_FlyingSlot = -1;
    internal bool Serenade_HasDrawnSword;
    internal int Serenade_IdleTicks;
    internal Vector2 Serenade_LastSwingAim;
    internal (Point Cursor, float Gravity)? Serenade_LastSwingInput;
    internal bool Serenade_MetSerenade;
    internal int Serenade_NextSwing;
    internal int Serenade_PetCount;
    internal int Serenade_PetWindow;
    internal int Serenade_RestTicks;
    internal string Serenade_SubtitleLine;
    internal int Serenade_SubtitleTicks;
    internal ReLogic.Utilities.SlotId Serenade_Voice = ReLogic.Utilities.SlotId.Invalid;
    internal int Serenade_VoiceCooldown;
    internal bool Serenade_WakeDialoguePending;
    #endregion
}
#endif
