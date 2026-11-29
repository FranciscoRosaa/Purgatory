using System;
using UnityEngine;

[Serializable]
public sealed class UpgradeBuffSettings
{
    [Header("Vitality - Vitality, Health Pack, Survivor, Juggernaut, Sacrifice")]
    [Min(0)] public int vitalityHealth=25, healthPackHealth=25, survivorHeal=10, juggernautHealth=50, sacrificeHealth=75;
    [Range(0f,1f)] public float sacrificeShare=.5f;
    [Header("Power - Power, Riposte, Adrenaline, Parry, War Cry")]
    public int powerDamage=2, riposteDamage=3, adrenalineDamage=3;
    [Range(0f,1f)] public float adrenalineHealthThreshold=.5f;
    [Min(.05f)] public float parryWindow=.45f, parryCooldown=8f;
    public int warCryDamage=4, warCryAllyPenalty=1;
    [Min(.1f)] public float warCryDuration=6f, warCryExhaustion=1f, warCryRadius=10f, warCryCooldown=12f;
    [Header("Force - Force, Shatter, Brute Force, Blackhole, Cataclysm, Domino")]
    public int forceDamage=2, shatterDamage=3, bruteForceDamage=2, blackholeDamage=3, cataclysmDamage=2, dominoDamage=10;
    [Min(0f)] public float baseKnockback=.6f, forceKnockback=1f, bruteForceKnockback=1.5f;
    [Min(0f)] public float shatterRadius=2f, blackholeRadius=3f, cataclysmRadius=2f;
    [Min(.1f)] public float blackholeDuration=1.2f, blackholePullSpeed=6f, cataclysmWindupMultiplier=1.5f, cataclysmCooldownMultiplier=1.5f;
    [Min(.1f)] public float dominoContactRadius=.8f, dominoDazeDuration=1.5f;
    [Range(0f,1f)] public float dominoDazeSpeed=.4f;
    [Header("Range - Range, Maestro, Evade, Reaper, Phantom Step, Eclipse")]
    [Min(0f)] public float meleeRange=.75f, maestroDistance=2f, reaperDistance=3f;
    public int rangeDamage=2, maestroDamage=2, reaperDamage=4, reaperEmpoweredDamage=12, phantomStepDamage=3;
    [Range(.05f,1f)] public float maestroCooldownMultiplier=.8f, phantomCooldownMultiplier=.6f, phantomDurationMultiplier=.18f;
    [Min(.1f)] public float eclipseCooldown=8f;
    [Header("Agility - Agility, Fleetfoot, Untouchable, Haste, Perfect Dodge, Shadowstep")]
    [Min(0f)] public float agilitySpeed=1f;
    [Min(1f)] public float fleetfootDistanceMultiplier=1.35f, hasteAttackSpeed=1.25f;
    [Range(.05f,1f)] public float fleetfootCooldownMultiplier=.75f, shadowstepDurationMultiplier=.2f, shadowstepCooldownMultiplier=.55f;
    [Min(.1f)] public float perfectDodgeShieldDuration=4f;
    [Header("Precision - Precision, Deadeye, Overload, Rhythm")]
    [Range(0f,1f)] public float precisionChance=.2f, precisionBonus=.2f, deadeyeChance=.15f, deadeyeBonus=.15f;
    public int overloadDamage=5;
    [Min(.1f)] public float overloadRadius=3f;
    [Min(1)] public int rhythmHits=4;
    [Header("Hybrids - Assassin, Giantslayer, Dismantle, Cleave")]
    public int assassinDamage=5, giantslayerHealthBaseline=80, giantslayerHealthStep=20, giantslayerDamageCap=3, dismantleDamagePenalty=2, cleaveDamage=8;
    [Min(.1f)] public float dismantleDistance=12f, dismantleWidth=1.5f, cleaveDistance=18f, cleaveWidth=3f, cleaveCooldown=8f;
    [Header("Hybrids - Chain, Cascade, Momentum, Cyclone")]
    [Min(.1f)] public float chainRadius=4f, cycloneRadius=4f;
    [Range(0f,1f)] public float chainDamageMultiplier=.5f, cascadeSecondaryMultiplier=.25f;
    [Min(1)] public int momentumMaxStacks=4, cycloneEvery=3;
    public int momentumDamagePerStack=1, cycloneDamage=3;
    [Min(0f)] public float momentumSpeedPerStack=1f;
    [Header("Hybrids - Bane, Bundle, Thorns")]
    [Range(0f,1f)] public float baneExecuteThreshold=.3f;
    public int baneBossDamage=5;
    [Min(1)] public int bundleTargets=3;
    [Min(0f)] public float thornsMultiplier=3f, thornsRadius=3f;
}
