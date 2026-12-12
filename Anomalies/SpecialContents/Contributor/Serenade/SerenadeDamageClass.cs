namespace Anomalies.SpecialContents.Contributor.Serenade;

public sealed class SerenadeDamageClass : DamageClass
{
    public override bool IsLoadingEnabled(Mod mod) => AnomalySpecialContentToggler.Serenade;

    public override StatInheritanceData GetModifierInheritance(DamageClass damageClass)
    {
        if (damageClass == Melee)
            return StatInheritanceData.Full;
        if (damageClass == Summon)
            return new StatInheritanceData(damageInheritance: 1f);
        return base.GetModifierInheritance(damageClass);
    }

    public override bool GetEffectInheritance(DamageClass damageClass) => damageClass == Melee;
}
