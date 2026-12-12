using Anomalies.Assets.Effects;

namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class SerenadeEffects : AnomalyEffectProvider
{
    public override string EffectDirectory => "Serenade";

    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    public static MiscShaderContainer SerenadeSweep;
}
