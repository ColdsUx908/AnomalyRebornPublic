namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class SerenadeFlyingSword : AnomalyModProjectile
{
    internal const float Returning = 1f;
    internal const float TipPixelX = 66.5f;
    internal static float DrawScale => SerenadeSlash.DefaultHeldScale * 0.7f;
    private const float Approaching = 1f;
    private const float Striking = 2f;
    private const int PetTicks = 36;
    private const int SummonSweepCooldown = 36;
    // Minimum ticks after slash 1, slash 2, and slash 3, respectively.
    private static readonly int[] _RecoveryTicksAfterSlash = [8, 8, 8];

    private int _TargetIndex = -1;
    private int _AttackSide;
    private int _Attack;
    private int _DashTicks;
    private int _Recovery;
    private int _ReturnTicks;
    private SerenadeFlightArc _ActiveArc;
    private int _SlashSlot = -1;
    private int _SlashIdentity;
    private int _SummonSweepCooldown;
    private bool _ClearingSummons;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 14;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    public override string LocalizationCategory => Serenade.ContentLocalizationCategory;

    public override string Texture => Serenade.CombatTexture;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.scale = DrawScale;
        Projectile.rotation = MathHelper.PiOver2;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.penetrate = -1;
        Projectile.DamageType = ModContent.GetInstance<SerenadeDamageClass>();
    }

    public override bool? CanDamage() => false;

    internal bool CanBePetted => Projectile.ai[0] != Returning && Projectile.ai[1] == 0f && Projectile.ai[2] == 0f;

    internal void BeginPetting()
    {
        Projectile.ai[2] = PetTicks;
        Projectile.netUpdate = true;
    }

    internal void StopEnemyCombat()
    {
        if (_DashTicks <= 0 || _ClearingSummons)
            return;

        CancelSlash();
        _DashTicks = 0;
        SetMovementPhase(0f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 2;
        bool returning = Projectile.ai[0] == Returning;
        if (returning)
        {
            Vector2 toHand = owner.MountedCenter - Projectile.Center;
            Projectile.velocity = toHand * 0.34f;
            if (Projectile.owner == Main.myPlayer)
            {
                CancelSlash();
                if (++_ReturnTicks >= 14 || toHand.LengthSquared() <= 10f * 10f)
                    Projectile.Kill();
            }
        }
        else if (Projectile.ai[2] > 0f)
            UpdatePetting(owner);
        else if (Projectile.owner == Main.myPlayer)
        {
            UpdateMovement(owner);
            if (Main.GameUpdateCount % 8 == 0)
                Projectile.netUpdate = true;
        }

        float angle = (returning || Projectile.ai[1] == Approaching) && Projectile.velocity.LengthSquared() > 2f
            ? Projectile.velocity.ToRotation()
            : MathHelper.PiOver2 * owner.gravDir;
        if (returning || Projectile.ai[1] != Striking)
            Projectile.rotation = Projectile.rotation.AngleLerp(angle, 0.28f);
        Lighting.AddLight(Projectile.Center, 0.38f, 0.07f, 0.28f);
    }

    private void UpdatePetting(Player owner)
    {
        if (owner.itemAnimation > 0 || owner.velocity.LengthSquared() > 9f)
        {
            Projectile.ai[2] = 0f;
            if (Projectile.owner == Main.myPlayer)
                Projectile.netUpdate = true;
            return;
        }

        float elapsed = PetTicks - Projectile.ai[2]--;
        float reach = MathHelper.SmoothStep(0f, 1f, elapsed / 10f);
        float stroke = MathF.Sin(elapsed * 0.55f) * reach;
        Vector2 besideHand = owner.MountedCenter + new Vector2(25f * owner.direction, (-10f + stroke * 1.5f) * owner.gravDir);
        Projectile.velocity = (besideHand - Projectile.Center) * 0.28f;
        float arm = (-MathHelper.PiOver2 * owner.direction + stroke * 0.18f) * owner.gravDir;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        if (!Main.dedServ && elapsed is 14f or 25f)
            Dust.NewDustPerfectAction(Projectile.Center, DustID.PinkTorch, dust =>
            {
                dust.velocity = new Vector2(0f, -1.8f * owner.gravDir);
                dust.scale = 0.9f;
                dust.noGravity = true;
            });
    }

    private void UpdateMovement(Player owner)
    {
        Rectangle viewport = GetViewport();
        if (_SummonSweepCooldown > 0)
            _SummonSweepCooldown--;

        if (_DashTicks > 0)
        {
            if (_ClearingSummons && (GetTarget(owner, viewport) != null || BossOnScreen(viewport)))
            {
                CancelSlash();
                FinishSummonSweep();
                return;
            }

            _DashTicks--;
            _ActiveArc.GetSwordPose(_ActiveArc.SwordTicks - _DashTicks, out Vector2 tip, out Vector2 axis);
            Projectile.Center = GetSwordCenter(tip, axis);
            Projectile.rotation = axis.ToRotation();

            if (_DashTicks == 0)
            {
                if (_ClearingSummons)
                    FinishSummonSweep();
                else
                {
                    SetMovementPhase(Approaching);
                    _Recovery = _RecoveryTicksAfterSlash[_Attack];
                    _Attack = (_Attack + 1) % _RecoveryTicksAfterSlash.Length;
                }
            }
            return;
        }

        NPC target = GetTarget(owner, viewport);
        bool attacksEnemies = owner.Anomaly.Serenade_EnemyCombatEnabled;
        int index = attacksEnemies && target != null ? target.whoAmI : -1;
        if (index != _TargetIndex)
        {
            _TargetIndex = index;
            _Attack = 0;
            _Recovery = 0;
            if (target != null)
                _AttackSide = owner.Center.X <= target.Center.X ? 1 : -1;
        }

        if (target == null || !attacksEnemies)
        {
            if (target == null && _SummonSweepCooldown == 0 && owner.itemAnimation == 0 && !BossOnScreen(viewport) &&
                FindRivalSummon(viewport) is Projectile rival)
            {
                ApproachSlash(rival.Center, owner.direction, sweepSummons: true);
                return;
            }

            SetMovementPhase(0f);
            if (Projectile.DistanceSQ(owner.Center) > 1000f * 1000f)
            {
                Projectile.Center = owner.Center;
                Projectile.velocity = Vector2.Zero;
                Projectile.netUpdate = true;
            }

            float bob = 6f * MathF.Sin((float)Main.GameUpdateCount * 0.11f);
            Vector2 idle = owner.MountedCenter + new Vector2(-owner.direction * 44f, -42f + bob);
            Vector2 desired = Vector2.Clamp((idle - Projectile.Center) * 0.16f, new Vector2(-18f), new Vector2(18f));
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.24f);
            return;
        }

        if (_Recovery > 0)
            _Recovery--;

        ApproachSlash(target.Center, _AttackSide, sweepSummons: false);
    }

    private void ApproachSlash(Vector2 target, int side, bool sweepSummons)
    {
        SetMovementPhase(Approaching);
        int arcIndex = sweepSummons ? 0 : _Attack;
        float scale = sweepSummons ? SerenadeSlash.LargeSweepScale : SerenadeFlightArc.CombatScale;
        Vector2 origin = SerenadeFlightArc.GetOrigin(arcIndex, side, target, scale);
        SerenadeFlightArc arc = new(arcIndex, side, origin, scale);
        arc.GetSwordPose(0, out Vector2 startTip, out Vector2 startAxis);
        Vector2 start = GetSwordCenter(startTip, startAxis);
        Vector2 offset = start - Projectile.Center;
        float distance = offset.Length();
        float speed = MathHelper.Clamp(distance * 0.27f, 38f, 104f);
        if ((!sweepSummons && _Recovery > 0) || distance > speed)
        {
            Projectile.velocity = offset.SafeNormalize(Vector2.Zero) * Math.Min(distance, speed);
            return;
        }

        int swing = sweepSummons ? SerenadeSlash.SummonSweep : _Attack + 3;
        Projectile.NewProjectileAction<SerenadeSlash>(Projectile.GetSource_FromAI(), origin, Vector2.UnitX * side,
            sweepSummons ? 0 : Projectile.damage, Projectile.knockBack, Projectile.owner, slash =>
            {
                slash.ai[0] = swing;
                slash.ai[1] = SerenadeFlightArc.TrailTicks;
                Projectile.Center = start;
                Projectile.rotation = startAxis.ToRotation();
                Projectile.velocity = Vector2.Zero;
                _ActiveArc = arc;
                _SlashSlot = slash.whoAmI;
                _SlashIdentity = slash.identity;
                _ClearingSummons = sweepSummons;
                _DashTicks = arc.SwordTicks;
                SetMovementPhase(Striking);
            });
    }

    private void FinishSummonSweep()
    {
        _DashTicks = 0;
        _ClearingSummons = false;
        _SummonSweepCooldown = SummonSweepCooldown;
        SetMovementPhase(Approaching);
    }

    private void CancelSlash()
    {
        if (_SlashSlot < 0)
            return;

        Projectile slash = Main.projectile[_SlashSlot];
        if (slash.active && slash.owner == Projectile.owner && slash.identity == _SlashIdentity && slash.ModProjectile is SerenadeSlash)
            slash.Kill();
        _SlashSlot = -1;
    }

    public override void OnKill(int timeLeft)
    {
        if (_ClearingSummons && Projectile.owner == Main.myPlayer)
            CancelSlash();
    }

    private static Vector2 GetSwordCenter(Vector2 tip, Vector2 axis) =>
        tip - axis * ((TipPixelX - 40f) * DrawScale);

    private void SetMovementPhase(float phase)
    {
        if (Projectile.ai[1] == phase)
            return;
        Projectile.ai[1] = phase;
        Projectile.netUpdate = true;
    }

    private static Rectangle GetViewport()
    {
        Vector2 topLeft = Main.Camera.ScaledPosition;
        Vector2 bottomRight = topLeft + Main.Camera.ScaledSize;
        int left = (int)MathF.Floor(topLeft.X);
        int top = (int)MathF.Floor(topLeft.Y);
        return new Rectangle(left, top, (int)MathF.Ceiling(bottomRight.X) - left, (int)MathF.Ceiling(bottomRight.Y) - top);
    }

    private NPC GetTarget(Player owner, Rectangle viewport)
    {
        NPC marked = owner.HasMinionAttackTargetNPC ? Main.npc[owner.MinionAttackTargetNPC] : null;
        if (marked != null && !IsOnScreen(marked, viewport))
            marked = null;
        if (marked is { boss: true })
            return marked;

        NPC current = _TargetIndex >= 0 ? Main.npc[_TargetIndex] : null;
        if (current != null && !IsOnScreen(current, viewport))
            current = null;
        if (current is { boss: true })
            return current;

        NPC best = null;
        float bestDistance = float.MaxValue;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsOnScreen(npc, viewport) || best is { boss: true } && !npc.boss)
                continue;

            float distance = npc.DistanceSQ(Projectile.Center);
            if (distance < bestDistance || npc.boss && best is { boss: false })
            {
                bestDistance = distance;
                best = npc;
            }
        }
        return best is { boss: true } ? best : marked ?? current ?? best;
    }

    private static bool BossOnScreen(Rectangle viewport)
    {
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.boss && !npc.friendly && npc.life > 0 && viewport.Intersects(npc.Hitbox))
                return true;
        }
        return false;
    }

    private Projectile FindRivalSummon(Rectangle viewport)
    {
        Projectile closest = null;
        float bestDistance = float.MaxValue;
        foreach (Projectile other in Main.ActiveProjectiles)
        {
            if (other.whoAmI == Projectile.whoAmI || !SerenadeSlash.IsOtherSummon(other, Projectile.owner) ||
                !viewport.Intersects(other.Hitbox))
                continue;

            float distance = Vector2.DistanceSquared(Projectile.Center, other.Center);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                closest = other;
            }
        }
        return closest;
    }

    private static bool IsOnScreen(NPC npc, Rectangle viewport) =>
        npc.active && npc.life > 0 && !npc.dontTakeDamage && viewport.Intersects(npc.Hitbox) &&
        (npc.boss ? !npc.friendly && !npc.immortal : npc.type == NPCID.TargetDummy || npc.CanBeChasedBy());

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.ai[0] != Returning && Projectile.ai[1] == Striking)
            return false;

        Texture2D texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
        Texture2D glowMask = ModContent.Request<Texture2D>(Serenade.CombatGlow).Value;
        Vector2 position = Projectile.Center - Main.screenPosition;
        Vector2 origin = texture.Size() * 0.5f;
        bool returning = Projectile.ai[0] == Returning;
        Color glow = returning ? new Color(114, 221, 255) : new Color(255, 83, 158);
        float trailStrength = MathHelper.Clamp(Projectile.velocity.Length() / 14f, 0.3f, 1f);
        for (int i = Projectile.oldPos.Length - 1; i > 0; i--)
        {
            Vector2 previous = Projectile.oldPos[i];
            if (previous == Vector2.Zero || Vector2.DistanceSquared(previous, Projectile.position) > 620f * 620f)
                continue;

            float fade = 1f - i / (float)Projectile.oldPos.Length;
            Color color = glow with { A = 0 };
            Vector2 trailPosition = previous + Projectile.Size * 0.5f - Main.screenPosition;
            Main.EntitySpriteDraw(glowMask, trailPosition, null, color * (fade * trailStrength * 0.48f),
                Projectile.oldRot[i], origin, Projectile.scale * MathHelper.Lerp(0.45f, 0.95f, fade), SpriteEffects.None);
        }
        Main.EntitySpriteDraw(texture, position, null, Color.White, Projectile.rotation, origin, Projectile.scale, SpriteEffects.None);
        Main.EntitySpriteDraw(glowMask, position, null, Color.Lerp(glow, Color.White, 0.78f),
            Projectile.rotation, origin, Projectile.scale, SpriteEffects.None);
        return false;
    }
}
