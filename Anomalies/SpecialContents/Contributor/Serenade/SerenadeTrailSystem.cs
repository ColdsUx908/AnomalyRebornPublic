namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class SerenadeTrailSystem : ModSystem
{
    private const int SweepSamples = 56;
    private const int FlightSamples = 64;
    private readonly VertexPositionColor[] _FlightVertices = new VertexPositionColor[FlightSamples * 2];
    private readonly (Vector2 Center, Vector2 Width, float Opacity, float Progress)[] _FlightSamples =
        new (Vector2, Vector2, float, float)[FlightSamples];
    private readonly VertexPositionColorTexture[] _SweepVertices = new VertexPositionColorTexture[SweepSamples * 2];
    private BasicEffect _Effect;
    private Asset<Texture2D> _SweepNoise;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ && AnomalySpecialContentToggler.Serenade;

    public override void Load() =>
        _SweepNoise = ModContent.Request<Texture2D>(Serenade.AssetPath + "SweepTurbulence", AssetRequestMode.AsyncLoad);

    public override void Unload()
    {
        BasicEffect previous = _Effect;
        _Effect = null;
        _SweepNoise = null;
        if (previous != null)
            Main.QueueMainThreadAction(previous.Dispose);
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        BlendState blend = device.BlendState;
        DepthStencilState depth = device.DepthStencilState;
        RasterizerState rasterizer = device.RasterizerState;
        Texture texture0 = device.Textures[0];
        SamplerState sampler0 = device.SamplerStates[0];
        bool drawing = false;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, device.Viewport.Width, device.Viewport.Height, 0f, -1f, 1f);
        Matrix transform = view * projection;
        try
        {
            foreach (Projectile projectile in Main.ActiveProjectiles)
            {
                if (projectile.ModProjectile is not SerenadeSlash slash ||
                    slash.TrailOpacity <= 0f)
                    continue;

                if (slash.Flying ? slash.FlightTrailHead <= 0f : slash.HeldTrailHead <= 0f)
                    continue;

                if (!drawing)
                {
                    drawing = true;
                    device.DepthStencilState = DepthStencilState.None;
                    device.RasterizerState = RasterizerState.CullNone;
                    device.BlendState = BlendState.AlphaBlend;
                    _Effect ??= new BasicEffect(device) { VertexColorEnabled = true };
                    _Effect.View = view;
                    _Effect.Projection = projection;
                }

                if (!slash.Flying)
                {
                    Asset<Effect> sweepEffect = SerenadeEffects.SerenadeSweep?.Asset;
                    Effect shader = AnomalyClientConfig.Instance.EnableShaders && sweepEffect?.State == AssetState.Loaded &&
                        _SweepNoise.State == AssetState.Loaded ? sweepEffect.Value : null;
                    DrawHeldSweep(device, shader, slash, transform);
                    continue;
                }

                DrawFlightTrail(device, slash);
            }
        }
        finally
        {
            if (drawing)
            {
                device.BlendState = blend;
                device.DepthStencilState = depth;
                device.RasterizerState = rasterizer;
                device.Textures[0] = texture0;
                device.SamplerStates[0] = sampler0;
            }
        }
    }

    private void DrawFlightTrail(GraphicsDevice device, SerenadeSlash slash)
    {
        Vector2 screenPosition = Main.screenPosition;
        float head = slash.FlightTrailHead;
        float opacity = slash.TrailOpacity;
        bool finisher = slash.Swing == 5;
        float capEdge = finisher ? 0f : SerenadeFlightArc.OuterEdge;
        for (int i = 0; i < FlightSamples; i++)
        {
            float progress = head * i / (FlightSamples - 1f);
            slash.GetFlightTrailSample(progress, out Vector2 center, out Vector2 width);
            float fadeIn = MathHelper.SmoothStep(0f, 1f, progress * 25f);
            float cap = MathHelper.SmoothStep(0f, 1f, (head - progress) * 18f);
            Vector2 bandCenter = center + width * (capEdge * (1f - cap));
            _FlightSamples[i] = (bandCenter - screenPosition, width * cap, opacity * fadeIn, progress);
        }

        Color glow = new(192, 181, 52, 0);
        Color rim = new(255, 241, 156);
        Color core = new(255, 255, 247);
        DrawFlightBand(device, -1.18f, SerenadeFlightArc.InnerEdge, Color.Transparent, glow * 0.52f);
        DrawFlightBand(device, SerenadeFlightArc.OuterEdge, 1.89f, glow * 0.68f, Color.Transparent);
        DrawFlightBand(device, SerenadeFlightArc.InnerEdge, -0.49f, glow, core);
        DrawFlightBand(device, -0.49f, 0.84f, core, core, finisher);
        DrawFlightBand(device, 0.84f, SerenadeFlightArc.OuterEdge, core, rim * 0.65f);
    }

    private void DrawFlightBand(GraphicsDevice device, float inner, float outer, Color innerColor, Color outerColor, bool goldCore = false)
    {
        Color gold = new(255, 223, 112);
        for (int i = 0; i < FlightSamples; i++)
        {
            (Vector2 center, Vector2 width, float opacity, float progress) = _FlightSamples[i];
            Color body = goldCore ? Color.Lerp(gold, innerColor, MathHelper.SmoothStep(0f, 1f, progress * 1.6f)) : innerColor;
            _FlightVertices[i * 2] = new(new Vector3(center + width * inner, 0f), body * opacity);
            _FlightVertices[i * 2 + 1] = new(new Vector3(center + width * outer, 0f), outerColor * opacity);
        }

        _Effect.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _FlightVertices, 0, _FlightVertices.Length - 2);
    }

    private void DrawHeldSweep(GraphicsDevice device, Effect shader, SerenadeSlash slash, Matrix transform)
    {
        float progress = slash.HeldTrailHead;
        float head = slash.GetHeldPlaneAngle(progress);
        float tail = Math.Min(slash.GetHeldPlaneAngle(Math.Max(0f, progress - 0.48f)), head + MathHelper.Pi);
        if (tail - head < 0.001f)
            return;

        Color tint = new(1f, 1f, 1f, slash.TrailOpacity);
        Player owner = Main.player[slash.Projectile.owner];
        Vector2 screenPosition = Main.screenPosition;
        for (int i = 0; i < SweepSamples; i++)
        {
            float factor = i / (SweepSamples - 1f);
            slash.GetTrailSample(owner, MathHelper.Lerp(tail, head, factor), out Vector2 hand, out Vector2 edge);
            Vector2 grip = hand - screenPosition;
            float width = MathHelper.SmoothStep(0.08f, slash.Swing == 2 ? 0.53f : 0.40f, factor);
            Vector2 inner = grip + edge * (0.98f - width);
            Vector2 outer = grip + edge * MathHelper.SmoothStep(0.98f, 1.13f, factor);
            Color innerColor = tint;
            Color outerColor = tint;
            if (shader is null)
            {
                float taper = MathHelper.SmoothStep(0f, 1f, factor / 0.27f) *
                    MathHelper.SmoothStep(0f, 1f, (1f - factor) / 0.035f);
                innerColor = Color.Transparent;
                outerColor = new Color(170, 238, 255) * (slash.TrailOpacity * taper);
            }
            _SweepVertices[2 * i] = new(new Vector3(inner, 0f), innerColor, new Vector2(factor, 0f));
            _SweepVertices[2 * i + 1] = new(new Vector3(outer, 0f), outerColor, new Vector2(factor, 1f));
        }

        if (shader is null)
            _Effect.CurrentTechnique.Passes[0].Apply();
        else
        {
            shader.Parameters["uTransform"].SetValue(transform);
            shader.Parameters["uSweepState"].SetValue(new Vector2(slash.HeldTrailTime, slash.Swing == 2 ? 1f : 0f));
            shader.Parameters["uNoise"].SetValue(_SweepNoise.Value);
            shader.CurrentTechnique.Passes["Pass0"].Apply();
        }
        device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _SweepVertices, 0, _SweepVertices.Length - 2);
    }

}
