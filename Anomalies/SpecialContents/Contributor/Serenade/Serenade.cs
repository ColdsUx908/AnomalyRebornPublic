using Anomalies.Assets.Effects;
using Microsoft.Xna.Framework.Input;

namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class Serenade : AnomalyModItem, IContributorItem
{
    private const string ContributorName = "Korvath";
    internal const string ContentLocalizationCategory = "SpecialContents.Contributor.Serenade";
    internal const int BaseDamage = 40;
    internal const string AssetPath = "Anomalies/SpecialContents/Contributor/Serenade/";
    internal const string CombatTexture = AssetPath + "SerenadeCombat";
    internal const string CombatGlow = CombatTexture + "_Glow";

    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    public override string LocalizationCategory => "SpecialContents.Contributor";

    public override void SetDefaults()
    {
        Item.width = 48;
        Item.height = 48;
        Item.damage = BaseDamage;
        Item.DamageType = ModContent.GetInstance<SerenadeDamageClass>();
        Item.knockBack = 2f;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useAnimation = 34;
        Item.useTime = 34;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<SerenadeSlash>();
        Item.shootSpeed = 1f;
        Item.autoReuse = true;
        Item.rare = ModContent.RarityType<SerenadeRarity>();
        Item.value = Item.sellPrice(gold: 1, silver: 50);
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanRightClick() => Main.playerInventory && Main.keyState.IsKeyDown(Keys.LeftAlt);

    public override void RightClick(Player player) => SerenadePlayer.ToggleEnemyCombat(player);

    public override bool ConsumeItem(Player player) => false;

    public override bool? CanAutoReuseItem(Player player) => player.altFunctionUse == 2 ? false : null;

    public override bool CanUseItem(Player player)
    {
        return !SerenadePlayer.IsFlying(player) || player.altFunctionUse == 2;
    }

    public override float UseSpeedMultiplier(Player player)
    {
        return player.altFunctionUse == 2 ? 34f / 15f : 34f / SerenadePlayer.NextSwingTime(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            SerenadePlayer.ToggleSword(player, source, damage, knockback);
            return false;
        }

        int combo = SerenadePlayer.TakeSwing(player);
        Vector2 aim = SerenadePlayer.GetSwingAim(player);
        int duration = player.itemAnimationMax;
        Projectile.NewProjectileAction(source, player.MountedCenter, aim, type, damage, knockback,
            player.whoAmI, projectile =>
            {
                projectile.ai[0] = combo;
                projectile.ai[1] = duration;
            });
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Starfury)
            .AddIngredient(ItemID.FallenStar, 30)
            .AddIngredient(ItemID.Lens, 5)
            .AddTile(TileID.SkyMill)
            .Register();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        AnomalyItemTooltipModifier modifier = new(Item, tooltips);
        int index = modifier.Valid ? modifier._LastTooltipIndex + 1 : tooltips.Count;
        IContributorItem.AddContributorItemIdentifier(Mod, tooltips, index);
        if (Main.keyState.PressingShift())
            IContributorItem.AddContributorItemOwnerIdentifier(Mod, tooltips, index + 1, ContributorName);
        else
        {
            modifier.Update();
            modifier.AddExpendedDisplayLine();
        }
    }

    public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
    {
        if (line.Mod == Mod.Name && line.Name == "Tooltip_ContributorItemOwnerIdentifier")
            return !DrawContributorName(line);

        bool itemName = line.Mod == "Terraria" && line.Name == "ItemName";
        bool description = line.Mod == "Terraria" && line.Name.StartsWith("Tooltip", StringComparison.Ordinal);
        if (!itemName && !description)
            return true;

        SerenadeRarity.Draw(line, itemName);
        return false;
    }

    private static bool DrawContributorName(DrawableTooltipLine line)
    {
        int nameIndex = line.Text.IndexOf(ContributorName, StringComparison.Ordinal);
        if (nameIndex < 0)
            return false;

        SpriteBatch batch = Main.spriteBatch;
        Vector2 start = new Vector2(line.X, line.Y) - (line.Origin * line.BaseScale).RotatedBy(line.Rotation);
        Color labelColor = line.OverrideColor ?? line.Color;
        int end = nameIndex + ContributorName.Length;
        Vector2 namePosition = PositionAfter(nameIndex);
        TODrawUtils.DrawBorderString(batch, line.Font, line.Text, start, Color.Black, 4, 1f, line.BaseScale, line.Rotation);
        DrawText(line.Text[..nameIndex], start, labelColor);
        if (end < line.Text.Length)
            DrawText(line.Text[end..], PositionAfter(end), labelColor);

        if (AnomalyClientConfig.Instance.EnableShaders && AnomalyCommonEffects.AnomalyTitle is MiscShaderContainer shader
            && shader.Asset.IsLoaded)
        {
            using (batch.Scope(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp))
            {
                shader.Data
                    .SetCustomParameter("uScreenResolution", Main.ScreenSize.ToVector2() * Math.Max(Main.UIScale, 1f) / 2f)
                    .SetCustomParameter("uPosition", namePosition * Main.UIScale)
                    .Apply();
                DrawText(ContributorName, namePosition, Color.White);
            }
        }
        else
            DrawText(ContributorName, namePosition, AnomalySharedData.AnomalyTitleColor);

        return true;

        Vector2 PositionAfter(int length) =>
            start + (new Vector2(line.Font.MeasureString(line.Text[..length]).X, 0f) * line.BaseScale).RotatedBy(line.Rotation);

        void DrawText(string text, Vector2 position, Color color) =>
            batch.DrawString(line.Font, text, position, color, line.Rotation, Vector2.Zero, line.BaseScale, SpriteEffects.None, 0f);
    }
}
