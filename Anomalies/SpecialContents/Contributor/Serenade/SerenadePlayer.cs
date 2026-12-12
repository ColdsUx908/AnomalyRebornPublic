namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed partial class SerenadePlayer : AnomalyPlayerBehavior
{
    private const int MaxFlightTicks = 120 * 60;
    private const int RestDuration = 30 * 60;
    private static readonly int[] _SwingTimes = [26, 25, 34];

    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    internal static bool IsFlying(Player player) => FindFlying(player) != null;
    internal static int NextSwingTime(Player player) =>
        _SwingTimes[player.Anomaly.Serenade_ComboTime > 0 ? player.Anomaly.Serenade_NextSwing : 0];

    private static bool HasSword(Player player) => player.HasItem(ModContent.ItemType<Serenade>()) ||
        Main.mouseItem.ModItem is Serenade;

    internal static int TakeSwing(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        int combo = state.Serenade_ComboTime > 0 ? state.Serenade_NextSwing : 0;
        state.Serenade_NextSwing = (combo + 1) % _SwingTimes.Length;
        state.Serenade_ComboTime = _SwingTimes[combo] + 25;
        return combo;
    }

    internal static Vector2 GetSwingAim(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        (Point Cursor, float Gravity) input = (Cursor: new Point(Main.mouseX, Main.mouseY), Gravity: player.gravDir);
        // Keep the previous aim when only the player or camera has moved.
        if (state.Serenade_LastSwingInput == input)
            return state.Serenade_LastSwingAim;

        Vector2 cursor = Main.MouseWorld;
        if (input.Gravity < 0f)
            cursor.Y = Main.screenPosition.Y + Main.screenHeight - input.Cursor.Y;

        Vector2 offset = cursor - player.MountedCenter;
        Vector2 fallback = state.Serenade_LastSwingInput.HasValue ? state.Serenade_LastSwingAim : Vector2.UnitX * player.direction;
        if (offset.X == 0f && offset.Y != 0f)
            offset.X = fallback.X < 0f ? -0.001f : 0.001f;

        state.Serenade_LastSwingInput = input;
        state.Serenade_LastSwingAim = offset.SafeNormalize(fallback);
        return state.Serenade_LastSwingAim;
    }

    internal static void ToggleSword(Player player, IEntitySource source, int damage, float knockback)
    {
        AnomalyPlayer state = player.Anomaly;
        if (state.Serenade_RestTicks > 0)
        {
            ShowSleepySubtitle(player);
            return;
        }

        Projectile flying = FindFlying(player);
        if (flying != null)
        {
            RecallSword(player, flying);
            SpeakNotice(player, "Recall");
            return;
        }

        Projectile.NewProjectileAction<SerenadeFlyingSword>(source, player.MountedCenter, Vector2.Zero,
            damage, knockback, player.whoAmI, projectile =>
            {
                state.Serenade_HasDrawnSword = true;
                state.Serenade_ComboTime = 0;
                state.Serenade_LastSwingInput = null;
                state.Serenade_FlyingSlot = projectile.whoAmI;
                state.Serenade_FlyingIdentity = projectile.identity;
                OnSwordReleased(player);
            });
    }

    private static void RecallSword(Player player, Projectile flying)
    {
        player.Anomaly.Serenade_FlyingSlot = -1;
        flying.ai[0] = SerenadeFlyingSword.Returning;
        flying.netUpdate = true;
    }

    public override void PostUpdate()
    {
        Player player = Player;
        AnomalyPlayer state = player.Anomaly;
        if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return;

        if (state.Serenade_ComboTime > 0)
            state.Serenade_ComboTime--;
        if (player.HeldItem.ModItem is not Serenade)
            state.Serenade_LastSwingInput = null;

        if (state.Serenade_RestTicks > 0)
            state.Serenade_RestTicks--;

        if (state.Serenade_HasDrawnSword && !HasSword(player))
            EndSession(player);
        else if (state.Serenade_FlyingSlot >= 0)
        {
            Projectile flying = FindFlying(player);
            if (flying == null)
                state.Serenade_FlyingSlot = -1;
            else if (++state.Serenade_FlightTicks >= MaxFlightTicks)
            {
                state.Serenade_FlightTicks = 0;
                state.Serenade_RestTicks = RestDuration;
                state.Serenade_WakeDialoguePending = true;
                RecallSword(player, flying);
                ShowSleepySubtitle(player);
            }
        }

        UpdateInteractions(player);
    }

    public override void UpdateDead()
    {
        Player player = Player;
        AnomalyPlayer state = player.Anomaly;
        if (state.Serenade_RestTicks > 0)
            state.Serenade_RestTicks--;
        if (state.Serenade_HasDrawnSword)
            EndSession(player);
        ResetInteractions(player);
    }

    private static Projectile FindFlying(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        if ((uint)state.Serenade_FlyingSlot >= Main.maxProjectiles)
            return null;

        Projectile projectile = Main.projectile[state.Serenade_FlyingSlot];
        return projectile.active && projectile.owner == player.whoAmI && projectile.identity == state.Serenade_FlyingIdentity &&
            projectile.type == ModContent.ProjectileType<SerenadeFlyingSword>() ? projectile : null;
    }

    private static void EndSession(Player player)
    {
        AnomalyPlayer state = player.Anomaly;
        Projectile flying = FindFlying(player);
        state.Serenade_FlyingSlot = -1;
        state.Serenade_HasDrawnSword = false;
        state.Serenade_FlightTicks = 0;
        state.Serenade_ComboTime = 0;
        state.Serenade_LastSwingInput = null;
        flying?.Kill();
    }
}
