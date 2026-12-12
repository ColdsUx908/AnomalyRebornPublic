namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class SerenadeRarity : ModRarity
{
    private static readonly Color _Crimson = new(249, 57, 115);
    private static readonly Color _Violet = new(152, 104, 236);
    private static readonly Color _Gold = new(255, 205, 109);

    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    public override Color RarityColor => Color.Lerp(_Crimson, _Gold,
        0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f));

    public override int GetPrefixedRarity(int offset, float valueMult) => Type;

    internal static void Draw(DrawableTooltipLine line, bool itemName)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.5f + 0.5f * MathF.Sin(time * 2.4f);
        Color shadow = Color.Lerp(_Violet, _Crimson, pulse);
        Color textColor = itemName
            ? Color.Lerp(new Color(255, 171, 203), new Color(255, 235, 184), pulse)
            : new Color(255, 213, 230);
        Vector2 position = new Vector2(line.X, line.Y) - (line.Origin * line.BaseScale).RotatedBy(line.Rotation);

        DrawParticles(line, position, time, itemName);
        SpriteBatch batch = Main.spriteBatch;
        batch.DrawString(line.Font, line.Text, position + new Vector2(1.5f, 1.5f), shadow * 0.65f,
            line.Rotation, Vector2.Zero, line.BaseScale, SpriteEffects.None, 0f);
        TODrawUtils.DrawBorderString(batch, line.Font, line.Text, position, Color.Black, 4, 1f, line.BaseScale, line.Rotation);
        batch.DrawString(line.Font, line.Text, position, textColor,
            line.Rotation, Vector2.Zero, line.BaseScale, SpriteEffects.None, 0f);
    }

    private static void DrawParticles(DrawableTooltipLine line, Vector2 position, float time, bool itemName)
    {
        Texture2D sparkle = AnomalyTextures.Extra.CrystalTextSparkle;
        Texture2D glow = AnomalyTextures.Extra.CrystalTextGlow;
        if (sparkle is null || glow is null)
            return;

        Vector2 size = line.Font.MeasureString(line.Text) * line.BaseScale;
        int count = Math.Clamp((int)(size.X / 64f) + 2, 3, itemName ? 8 : 11);
        for (int i = 0; i < count; i++)
        {
            float phase = time * (0.36f + i % 3 * 0.07f) + i * 0.618f;
            float age = phase - MathF.Floor(phase);
            float strength = MathF.Sin(age * MathHelper.Pi);
            float x = size.X * (i + 0.27f + age * 0.46f) / count;
            float y = size.Y * (0.33f + i % 2 * 0.36f) - age * 6f;
            Vector2 center = position + new Vector2(x, y).RotatedBy(line.Rotation);
            Color tint = (i % 3) switch { 0 => _Gold, 1 => _Crimson, _ => _Violet };
            tint.A = 0;
            float diameter = (itemName ? 4f : 5.4f) * (0.65f + strength * 0.35f);
            if (itemName)
            {
                // CrystalTextGlow is a tall strip. Size each axis to keep the halo near the glyphs.
                Vector2 glowScale = new(diameter * 1.8f / glow.Width, diameter * 2.4f / glow.Height);
                Main.spriteBatch.Draw(glow, center, null, tint * (strength * 0.32f), 0f,
                    glow.Size() * 0.5f, glowScale, SpriteEffects.None, 0f);
            }
            Main.spriteBatch.Draw(sparkle, center, null, tint * (strength * 0.86f), i * 0.31f,
                sparkle.Size() * 0.5f, diameter / Math.Max(sparkle.Width, sparkle.Height), SpriteEffects.None, 0f);
        }
    }
}
