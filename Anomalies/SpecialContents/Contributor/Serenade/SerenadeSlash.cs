namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class SerenadeSlash : AnomalyModProjectile
{
    private static readonly float[] _DamageMultipliers = [1f, 1.25f, 1.5f, 1.1f, 1.6f, 1.5f];
    private const int RetaliationSwing = 6;
    internal const int SummonSweep = 7;
    private const int RetaliationDamage = 250;
    internal const float LargeSweepScale = 2f;
    private static readonly SoundStyle _BellHit = new(Serenade.AssetPath + "SerenadeBellHit")
    {
        Volume = 0.68f,
        PitchVariance = 0.035f,
        MaxInstances = 4
    };
    private static readonly Vector2 _GripPixel = new(13f, 20f);
    private const Player.CompositeArmStretchAmount ArmStretch = Player.CompositeArmStretchAmount.Full;
    private const float GripToTip = 61f;
    private const float HeldScaleMultiplier = 3f / 5f;
    private const float ReleasePlaneTilt = 0.88f;
    private const float ReleaseFinishOffset = 28f * (MathHelper.Pi / 180f);
    private const float BackFinishOffset = 110f * (MathHelper.Pi / 180f);
    private const float ReleasePerspectiveDepth = 250f / 900f;
    private const float ReleaseStrikeEnd = 0.72f;
    private const float FollowThroughEnd = ReleaseStrikeEnd + (1f - ReleaseStrikeEnd) * 0.60f;
    private const float MaxHeldReach = GripToTip * 4f * HeldScaleMultiplier / (1f - ReleasePerspectiveDepth);
    private const float MaxHandSweep = 48f;
    private static readonly float _ReleaseFlatten = MathF.Cos(ReleasePlaneTilt);
    private static readonly float _ReleaseDepth = MathF.Sin(ReleasePlaneTilt);
    private static readonly float _ReleaseFinishAngle =
        MathF.Atan2(-MathF.Sin(ReleaseFinishOffset) / _ReleaseFlatten, MathF.Cos(ReleaseFinishOffset));

    private readonly record struct HeldSwing(float StrikeStart, float StrikeEnd, float Scale);

    private readonly record struct BladePose(float Rotation, float Scale)
    {
        internal Vector2 Edge => Rotation.ToRotationVector2() * (GripToTip * Scale);
    }

    private static readonly HeldSwing[] _HeldSwings =
    [
        new(0.15f, 0.61f, 3.45f),
        new(0.17f, 0.62f, 3.55f),
        new(0.22f, 0.68f, 3.73f)
    ];

    internal static float DefaultHeldScale => _HeldSwings[0].Scale * HeldScaleMultiplier;

    private BladePose _HeldBlade;
    private float _Facing;
    private float _Turn;
    private int _Age;
    private int _ImpactAge;
    private int _EmittedSparks;
    private float _PreviousProgress;

    internal int Swing => (int)Projectile.ai[0];
    internal bool Flying => Swing >= 3;
    private bool Retaliating => Swing == RetaliationSwing;
    private bool LargeSweep => Retaliating || Swing == SummonSweep;
    private int Duration => Math.Max(1, (int)Projectile.ai[1]);
    private HeldSwing Pattern => _HeldSwings[Swing];
    private int HitPause => Math.Min(Swing == 2 ? 4 : 3, Duration / 8);
    private int PausedTicks => _ImpactAge == 0 ? 0 : Math.Clamp(_Age - _ImpactAge, 0, HitPause);
    private float Progress => MathHelper.Clamp((_Age - PausedTicks) / (float)Duration, 0f, 1f);
    private float StrikeProgress => MathHelper.Clamp((Progress - Pattern.StrikeStart) /
        (Pattern.StrikeEnd - Pattern.StrikeStart), 0f, 1f);
    internal float HeldTrailHead => ReleaseProgress(Progress);
    internal float HeldTrailTime => _Age / 60f;
    internal float FlightTrailHead => SerenadeFlightArc.Progress(_Age);
    private SerenadeFlightArc FlightArc => new(LargeSweep ? 0 : Swing - 3,
        Projectile.velocity.X < 0f ? -1 : 1, Projectile.Center, LargeSweep ? LargeSweepScale : SerenadeFlightArc.CombatScale);
    internal float TrailOpacity => Flying
        ? MathHelper.SmoothStep(0f, 1f, _Age / 3f)
            * MathHelper.SmoothStep(0f, 1f, (Duration - _Age) / (float)(SerenadeFlightArc.TrailTicks - SerenadeFlightArc.MotionTicks))
        : MathHelper.Clamp((1f - HeldTrailHead) * 1.9f, 0f, 1f)
            * MathHelper.Clamp((Duration - _Age) / 3f, 0f, 1f);
    private static readonly Color _Cyan = new(62, 220, 255);
    private static readonly Color _Ice = new(214, 251, 255);

    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    public override string LocalizationCategory => Serenade.ContentLocalizationCategory;

    public override string Texture => Serenade.CombatTexture;

    public override void SetStaticDefaults() => ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<SerenadeDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    internal static bool TryRetaliate(Player owner, Projectile sword)
    {
        int side = sword.Center.X <= owner.Center.X ? 1 : -1;
        Vector2 origin = SerenadeFlightArc.GetOrigin(0, side, owner.Center, LargeSweepScale);
        bool spawned = false;
        Projectile.NewProjectileAction<SerenadeSlash>(sword.GetSource_FromAI(), origin, Vector2.UnitX * side,
            0, 0f, owner.whoAmI, projectile =>
            {
                projectile.ai[0] = RetaliationSwing;
                projectile.ai[1] = SerenadeFlightArc.TrailTicks;
                spawned = true;
            });
        return spawned;
    }

    protected override void SendAnomalyExtraAI(BinaryWriter writer) => writer.Write((ushort)_ImpactAge);

    protected override void ReceiveAnomalyExtraAI(BinaryReader reader) => _ImpactAge = reader.ReadUInt16();

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || (owner.dead && !Retaliating) || (!Flying && owner.HeldItem.ModItem is not Serenade) || _Age >= Duration)
        {
            Projectile.Kill();
            return;
        }

        int handedness = Projectile.velocity.X < 0f ? -1 : 1;
        _Facing = Projectile.velocity.ToRotation();
        _PreviousProgress = Progress;
        _Age++;
        if (!Flying)
        {
            _Turn = handedness * owner.gravDir;
            PoseHeldBlade(owner, handedness);
            return;
        }

        if (!Main.dedServ && _Age == 1)
        {
            float pitch = Swing switch { 3 => -0.12f, 4 => 0.18f, _ => -0.22f };
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = pitch }, FlightArc.PointAt(0f));
        }

        if (!LargeSweep || Projectile.owner != Main.myPlayer || owner.dead || _Age > SerenadeFlightArc.MotionTicks)
            return;

        if (Swing == SummonSweep)
            HitSummons(owner);
        else if (_ImpactAge == 0 && FlightSlashIntersects(owner.Hitbox))
        {
            _ImpactAge = _Age;
            SoundEngine.PlaySound(_BellHit, owner.Center);
            owner.Hurt(new Player.HurtInfo
            {
                DamageSource = PlayerDeathReason.ByCustomReason(NetworkText.FromKey(
                    SerenadePlayer.DialogueKey + "PettingDeath", owner.name)),
                SourceDamage = RetaliationDamage,
                Damage = RetaliationDamage,
                CooldownCounter = ImmunityCooldownID.General,
                Dodgeable = false
            });
        }
    }

    internal static bool IsOtherSummon(Projectile summon, int owner) =>
        summon.owner == owner && summon.ModProjectile is not SerenadeFlyingSword &&
        (summon.minion || summon.sentry || IsPetProjectile(summon.type));

    private static bool IsPetProjectile(int type) =>
        ((uint)type < Main.projPet.Length && Main.projPet[type]) || IsLightPetProjectile(type);

    private static bool IsLightPetProjectile(int type) =>
        (uint)type < ProjectileID.Sets.LightPet.Length && ProjectileID.Sets.LightPet[type];

    private void HitSummons(Player owner)
    {
        foreach (Projectile summon in Main.ActiveProjectiles)
        {
            if (!IsOtherSummon(summon, owner.whoAmI) || !FlightSlashIntersects(summon.Hitbox))
                continue;

            if (!summon.minion && !summon.sentry && IsPetProjectile(summon.type))
                DismissPet(owner, summon.type);

            Vector2 impact = summon.Center;
            summon.Kill();
            SoundEngine.PlaySound(_BellHit, impact);
            for (int i = 0; i < 8; i++)
                AddSpark(impact, Main.rand.NextVector2Circular(3f, 3f), new Color(255, 153, 211), 1f);
        }
    }

    private static void DismissPet(Player owner, int projectileType)
    {
        int equipSlot = IsLightPetProjectile(projectileType) ? 1 : 0;
        Item equipped = owner.miscEquips[equipSlot];
        if (equipped.shoot == projectileType && equipped.buffType > 0)
        {
            owner.hideMisc[equipSlot] = true;
            owner.ClearBuff(equipped.buffType);
        }

        foreach (Item petItem in ContentSamples.ItemsByType.Values)
        {
            if (petItem.shoot == projectileType && petItem.buffType > 0 && owner.HasBuff(petItem.buffType))
                owner.ClearBuff(petItem.buffType);
        }
    }

    private void PoseHeldBlade(Player owner, int handedness)
    {
        owner.ChangeDir(handedness);
        _HeldBlade = ProjectBlade(GetHeldPlaneAngle(HeldTrailHead));
        Vector2 edge = _HeldBlade.Edge;
        owner.SetCompositeArmFront(true, ArmStretch, GetArmRotation(owner, edge));
        owner.heldProj = Projectile.whoAmI;
        Projectile.Center = GetHandPosition(owner, edge);
        Lighting.AddLight(Projectile.Center + edge, 0.12f, 0.35f, 0.43f);

        if (Main.dedServ)
            return;

        if (_PreviousProgress < Pattern.StrikeStart && Progress >= Pattern.StrikeStart)
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = Swing == 2 ? -0.34f : 0.12f, Volume = 0.75f }, Projectile.Center);

        int sparks = Swing == 2 ? 11 : 7;
        int passed = (int)(StrikeProgress * sparks);
        for (; _EmittedSparks < passed; _EmittedSparks++)
        {
            float sample = MathHelper.Lerp(Pattern.StrikeStart, Pattern.StrikeEnd, (_EmittedSparks + 0.5f) / sparks);
            BladePose blade = ProjectBlade(GetHeldPlaneAngle(ReleaseProgress(sample)));
            Vector2 sampleEdge = blade.Edge;
            Vector2 tip = GetHandPosition(owner, sampleEdge, addGfxOffY: true) + sampleEdge;
            Vector2 drift = (blade.Rotation - _Turn * MathHelper.PiOver2).ToRotationVector2() *
                Main.rand.NextFloat(0.7f, 2.4f);
            AddSpark(tip + Main.rand.NextVector2Circular(4f, 4f), drift, _EmittedSparks % 3 == 0 ? _Ice : _Cyan, 0.8f);
        }
    }

    private static float GetArmRotation(Player owner, Vector2 vector) =>
        (vector.ToRotation() - owner.fullRotation) * owner.gravDir - MathHelper.PiOver2;

    private static Vector2 GetHandPosition(Player owner, Vector2 vector, bool addGfxOffY = false)
    {
        Vector2 hand = owner.GetFrontHandPosition(ArmStretch, GetArmRotation(owner, vector));
        // GetFrontHandPosition measures in upright player space.
        if (owner.gravDir < 0f)
            hand.Y = 2f * owner.position.Y + owner.height - hand.Y;
        return owner.RotatedRelativePoint(hand, reverseRotation: false, addGfxOffY: addGfxOffY);
    }

    private float ReleaseProgress(float progress)
    {
        HeldSwing swing = Pattern;
        if (progress <= swing.StrikeEnd)
            return Math.Max(0f, (progress - swing.StrikeStart) / (swing.StrikeEnd - swing.StrikeStart)) * ReleaseStrikeEnd;

        return MathHelper.Lerp(ReleaseStrikeEnd, 1f, (progress - swing.StrikeEnd) / (1f - swing.StrikeEnd));
    }

    internal float GetHeldPlaneAngle(float progress)
    {
        if (progress <= ReleaseStrikeEnd)
        {
            float swing = 1f - MathF.Pow(1f - Math.Min(progress * 1.4f, 1f), 3f);
            return MathHelper.Lerp(MathHelper.Pi, _ReleaseFinishAngle, swing);
        }

        // Anchor the finish to the player's back even when aiming steeply.
        float bodyFacing = Projectile.velocity.X < 0f ? MathHelper.Pi : 0f;
        float relative = (bodyFacing - _Turn * BackFinishOffset - _Facing) * _Turn;
        float back = MathF.Atan2(MathF.Sin(relative) / _ReleaseFlatten, MathF.Cos(relative));
        if (back > 0f)
            back -= MathHelper.TwoPi;
        float followThrough = (progress - ReleaseStrikeEnd) / (FollowThroughEnd - ReleaseStrikeEnd);
        return MathHelper.SmoothStep(_ReleaseFinishAngle, Math.Min(_ReleaseFinishAngle, back), followThrough);
    }

    private BladePose ProjectBlade(float angle)
    {
        (float sine, float cosine) = MathF.SinCos(angle);
        Vector3 bladePoint = new(cosine, sine * _ReleaseFlatten, sine * _ReleaseDepth);
        float perspectiveScale = 1f / (1f - bladePoint.Z * ReleasePerspectiveDepth);
        Vector2 blade = new Vector2(bladePoint.X, bladePoint.Y * _Turn) * perspectiveScale;
        return new BladePose(_Facing + blade.ToRotation(), blade.Length() * Pattern.Scale * HeldScaleMultiplier);
    }

    internal void GetTrailSample(Player owner, float planeAngle, out Vector2 hand, out Vector2 edge)
    {
        edge = ProjectBlade(planeAngle).Edge;
        hand = GetHandPosition(owner, edge, addGfxOffY: true);
    }

    internal void GetFlightTrailSample(float progress, out Vector2 center, out Vector2 width)
    {
        SerenadeFlightArc arc = FlightArc;
        center = arc.PointAt(progress);
        width = arc.OuterNormalAt(progress) * arc.HalfWidthAt(progress);
    }

    public override bool? CanDamage() => !LargeSweep && (Flying
        ? _Age > 0 && _Age <= SerenadeFlightArc.MotionTicks
        : Progress >= Pattern.StrikeStart && _PreviousProgress <= Pattern.StrikeEnd);

    public override bool? CanHitNPC(NPC target) => target.friendly ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Flying)
            return FlightSlashIntersects(targetHitbox);

        float first = Math.Max(_PreviousProgress, Pattern.StrikeStart);
        float last = Math.Min(Progress, Pattern.StrikeEnd);
        if (first > last)
            return false;

        float width = Swing == 2 ? 42f : 34f;
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        float maxDistance = MaxHeldReach + MaxHandSweep + width * 0.5f;
        if (Vector2.DistanceSquared(Projectile.Center, nearest) > maxDistance * maxDistance)
            return false;

        // Equal angle steps in the sweep plane keep the fast opening from skipping targets.
        Player owner = Main.player[Projectile.owner];
        float start = GetHeldPlaneAngle(ReleaseProgress(first));
        float end = GetHeldPlaneAngle(ReleaseProgress(last));
        float arc = MathF.Abs(end - start);
        int samples = Math.Max(1, (int)MathF.Ceiling(arc * MaxHeldReach / (10f * _ReleaseFlatten)));
        for (int i = 0; i <= samples; i++)
        {
            Vector2 edge = ProjectBlade(MathHelper.Lerp(start, end, i / (float)samples)).Edge;
            Vector2 hand = GetHandPosition(owner, edge);
            if (BladeIntersects(targetHitbox, hand, hand + edge, width))
                return true;
        }
        return false;
    }

    private bool FlightSlashIntersects(Rectangle targetHitbox)
    {
        float from = SerenadeFlightArc.Progress(_Age - 1);
        float to = FlightTrailHead;
        int samples = LargeSweep ? 32 : 21;
        for (int i = 0; i <= samples; i++)
        {
            GetFlightTrailSample(MathHelper.Lerp(from, to, i / (float)samples), out Vector2 center, out Vector2 span);
            if (span != Vector2.Zero && BladeIntersects(targetHitbox, center + span * SerenadeFlightArc.InnerEdge,
                center + span * SerenadeFlightArc.OuterEdge, LargeSweep ? 24f : 12f * SerenadeFlightArc.CombatScale, checkSight: !LargeSweep))
                return true;
        }
        return false;
    }

    private static bool BladeIntersects(Rectangle box, Vector2 start, Vector2 tip, float width, bool checkSight = true)
    {
        return RotatedRectangle.FromLineSegment(start, tip, width).Collides(box) &&
            (!checkSight || Collision.CanHitLine(start, 1, 1, box.Center.ToVector2(), 1, 1));
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= _DamageMultipliers[Swing];

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        if (!Main.dedServ)
            SoundEngine.PlaySound(_BellHit, target.Center);

        SerenadePlayer.OnSwordHit(Main.player[Projectile.owner]);

        if (Flying)
            return;

        if (_ImpactAge == 0)
        {
            _ImpactAge = _Age;
            Projectile.netUpdate = true;
        }

        Vector2 axis = _HeldBlade.Rotation.ToRotationVector2();
        Vector2 tip = Projectile.Center + _HeldBlade.Edge;
        Vector2 contact = Vector2.Clamp(tip, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
        int count = Swing == 2 ? 15 : 9;
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = axis.RotatedByRandom(0.9f) * Main.rand.NextFloat(2.2f, count == 15 ? 8.2f : 5.6f);
            AddSpark(contact, velocity, i % 3 == 0 ? _Ice : _Cyan, count == 15 ? 1.16f : 0.9f);
        }
    }

    private static void AddSpark(Vector2 position, Vector2 velocity, Color color, float scale)
    {
        Dust.NewDustPerfectAction(position, DustID.WhiteTorch, spark =>
        {
            spark.velocity = velocity;
            spark.color = color;
            spark.scale = scale;
            spark.noGravity = true;
        });
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Flying)
        {
            SerenadeFlightArc arc = FlightArc;
            if (_Age < arc.SwordTicks)
                DrawFlyingSword(arc);
            return false;
        }

        if (_Age == 0)
            return false;

        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Texture2D glowMask = ModContent.Request<Texture2D>(Serenade.CombatGlow).Value;
        Vector2 hand = GetHandPosition(Main.player[Projectile.owner], _HeldBlade.Edge, addGfxOffY: true) - Main.screenPosition;
        SpriteEffects flip = _Turn < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Main.EntitySpriteDraw(texture, hand, null, Color.White, _HeldBlade.Rotation, _GripPixel, _HeldBlade.Scale, flip);
        Main.EntitySpriteDraw(glowMask, hand, null, _Ice, _HeldBlade.Rotation, _GripPixel, _HeldBlade.Scale, flip);
        return false;
    }

    private void DrawFlyingSword(SerenadeFlightArc arc)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Texture2D glow = ModContent.Request<Texture2D>(Serenade.CombatGlow).Value;
        arc.GetSwordPose(_Age, out Vector2 tip, out Vector2 axis);
        Vector2 position = tip - Main.screenPosition;
        float rotation = axis.ToRotation();
        Vector2 origin = new(SerenadeFlyingSword.TipPixelX, texture.Height * 0.5f);
        float scale = SerenadeFlyingSword.DrawScale;
        Main.EntitySpriteDraw(texture, position, null, Color.White, rotation, origin, scale, SpriteEffects.None);
        Main.EntitySpriteDraw(glow, position, null, new Color(255, 237, 181), rotation, origin, scale, SpriteEffects.None);
    }
}
