using Microsoft.Xna.Framework.Input;
using ReLogic.Utilities;
using Terraria.GameInput;
using Terraria.UI;

namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed partial class SerenadePlayer
{
    internal const string DialogueKey = AnomalySharedData.ModLocalizationPrefix + Serenade.ContentLocalizationCategory + ".Dialogue.";
    private const int FirstReleaseLineCount = 4;
    private const int FirstReleaseLineDuration = 210;
    private const int PetPatienceWindow = 8 * 60;

    public override void SaveData(TagCompound tag)
    {
        Player player = Player;
        if (player.Anomaly.Serenade_MetSerenade)
            tag["metSerenade"] = true;
        if (player.Anomaly.Serenade_WakeDialoguePending)
            tag["serenadeWakeDialoguePending"] = true;
        if (!player.Anomaly.Serenade_EnemyCombatEnabled)
            tag["serenadeEnemyCombatDisabled"] = true;
    }

    public override void LoadData(TagCompound tag)
    {
        Player player = Player;
        player.Anomaly.Serenade_MetSerenade = tag.GetBool("metSerenade");
        player.Anomaly.Serenade_WakeDialoguePending = tag.GetBool("serenadeWakeDialoguePending");
        player.Anomaly.Serenade_EnemyCombatEnabled = !tag.GetBool("serenadeEnemyCombatDisabled");
    }

    internal static void ToggleEnemyCombat(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        state.Serenade_EnemyCombatEnabled = !state.Serenade_EnemyCombatEnabled;
        if (!state.Serenade_EnemyCombatEnabled && FindFlying(player)?.ModProjectile is SerenadeFlyingSword sword)
            sword.StopEnemyCombat();

        SpeakNotice(player, state.Serenade_EnemyCombatEnabled ? "CombatEnabled" : "CombatDisabled");
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        Player player = Player;
        AnomalyPlayer state = player.Anomaly;
        if (player.whoAmI != Main.myPlayer || !Main.keyState.IsKeyDown(Keys.R) || Main.oldKeyState.IsKeyDown(Keys.R) ||
            Main.drawingPlayerChat || Main.editSign || Main.editChest || Main.ingameOptionsWindow || Main.mapFullscreen ||
            player.itemAnimation > 0 || player.velocity.LengthSquared() > 9f ||
            FindFlying(player)?.ModProjectile is not SerenadeFlyingSword { CanBePetted: true } sword ||
            Vector2.DistanceSquared(player.MountedCenter, sword.Projectile.Center) > 120f * 120f)
            return;

        if (state.Serenade_PetWindow == 0)
            state.Serenade_PetCount = 0;
        state.Serenade_PetWindow = PetPatienceWindow;
        if (++state.Serenade_PetCount >= 3)
        {
            if (!SerenadeSlash.TryRetaliate(player, sword.Projectile))
            {
                state.Serenade_PetCount = 2;
                return;
            }

            state.Serenade_PetCount = state.Serenade_PetWindow = 0;
            SpeakNotice(player, "PettingRetaliation");
            sword.Projectile.Kill();
            return;
        }

        sword.BeginPetting();
        SpeakNotice(player, state.Serenade_PetCount == 1 ? "Petting" : "PettingAgain");
    }

    private static void OnSwordReleased(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        state.Serenade_IdleTicks = 0;
        bool startingIntroduction = !state.Serenade_MetSerenade && state.Serenade_FirstReleaseLine == 0;
        if (startingIntroduction)
            AdvanceFirstRelease(player);
        if (state.Serenade_WakeDialoguePending)
        {
            state.Serenade_WakeDialoguePending = false;
            SpeakNotice(player, "Wake" + Main.rand.Next(1, 6));
        }
        else if (!startingIntroduction)
            SpeakNotice(player, "Redeploy");
    }

    internal static void OnSwordHit(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        state.Serenade_IdleTicks = 0;
        if (state.Serenade_FirstReleaseLine == 0 && state.Serenade_VoiceCooldown == 0)
            SpeakRandom(player, "Battle", 4, cooldown: 9 * 60);
    }

    private static void ShowSleepySubtitle(Player player) => SpeakNotice(player, "Sleepy");

    private static void UpdateInteractions(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        if (state.Serenade_VoiceCooldown > 0)
            state.Serenade_VoiceCooldown--;
        if (state.Serenade_SubtitleTicks > 0 && --state.Serenade_SubtitleTicks == 0 && state.Serenade_FirstReleaseLine > 0)
        {
            if (state.Serenade_FirstReleaseResumeTicks > 0)
            {
                state.Serenade_SubtitleLine = $"FirstRelease{state.Serenade_FirstReleaseLine}";
                state.Serenade_SubtitleTicks = state.Serenade_FirstReleaseResumeTicks;
                state.Serenade_FirstReleaseResumeTicks = 0;
            }
            else
                AdvanceFirstRelease(player);
        }
        if (state.Serenade_PetWindow > 0)
            state.Serenade_PetWindow--;

        if (FindFlying(player)?.ModProjectile is not SerenadeFlyingSword { CanBePetted: true })
        {
            state.Serenade_IdleTicks = 0;
            return;
        }

        if (++state.Serenade_IdleTicks >= 24 * 60 && state.Serenade_FirstReleaseLine == 0 && state.Serenade_VoiceCooldown == 0)
        {
            SpeakRandom(player, "Idle", 6);
            state.Serenade_IdleTicks = 0;
        }
    }

    private static void AdvanceFirstRelease(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        if (++state.Serenade_FirstReleaseLine > FirstReleaseLineCount)
        {
            state.Serenade_FirstReleaseLine = 0;
            state.Serenade_MetSerenade = true;
            return;
        }
        Speak(player, $"FirstRelease{state.Serenade_FirstReleaseLine}", duration: FirstReleaseLineDuration);
    }

    private static void SpeakNotice(Player player, string line)
    {
        AnomalyPlayer state = player.Anomaly;
        if (state.Serenade_FirstReleaseLine > 0 && state.Serenade_FirstReleaseResumeTicks == 0)
            state.Serenade_FirstReleaseResumeTicks = state.Serenade_SubtitleTicks;
        Speak(player, line);
    }

    private static void SpeakRandom(Player player, string group, int count, int cooldown = 180) =>
        Speak(player, group + Main.rand.Next(1, count + 1), cooldown: cooldown);

    private static void Speak(Player player, string line, int cooldown = 180, int duration = 180)
    {
        AnomalyPlayer state = player.Anomaly;
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        if (SoundEngine.TryGetActiveSound(state.Serenade_Voice, out ActiveSound previous))
            previous.Stop();

        state.Serenade_VoiceCooldown = Math.Max(cooldown, duration);
        state.Serenade_Voice = SoundEngine.PlaySound(SoundID.LucyTheAxeTalk, player.Top);
        state.Serenade_SubtitleLine = line;
        state.Serenade_SubtitleTicks = duration;
    }

    internal static void DrawSubtitle(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        if (state.Serenade_SubtitleTicks <= 0 || player.dead)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 top = Vector2.Transform(player.RotatedRelativePoint(player.Top) - Main.screenPosition, view);
        Vector2 bottom = Vector2.Transform(player.RotatedRelativePoint(player.Bottom) - Main.screenPosition, view);
        Vector2 above = top.Y <= bottom.Y ? top : bottom;
        above.Y -= 18f;

        float opacity = MathHelper.Clamp(state.Serenade_SubtitleTicks / 20f, 0f, 1f);
        Utils.DrawBorderString(Main.spriteBatch, Language.GetTextValue(DialogueKey + state.Serenade_SubtitleLine),
            above, new Color(255, 205, 161) * opacity, scale: Main.UIScale, anchorx: 0.5f, anchory: 1f);
    }

    private static void ResetInteractions(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        state.Serenade_IdleTicks = 0;
        state.Serenade_PetWindow = 0;
        state.Serenade_PetCount = 0;
        state.Serenade_SubtitleTicks = 0;
        state.Serenade_FirstReleaseLine = 0;
        state.Serenade_FirstReleaseResumeTicks = 0;
    }
}

public sealed class SerenadeSubtitleSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ && AnomalySpecialContentToggler.Serenade;
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseText = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (mouseText < 0)
            mouseText = layers.Count;

        layers.Insert(mouseText, new LegacyGameInterfaceLayer("Anomalies: Serenade subtitle", () =>
        {
            if (!Main.gameMenu && !Main.mapFullscreen)
                SerenadePlayer.DrawSubtitle(Main.LocalPlayer);
            return true;
        }, InterfaceScaleType.None));
    }
}
