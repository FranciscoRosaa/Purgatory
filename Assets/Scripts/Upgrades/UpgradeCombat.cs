using System;
using UnityEngine;

internal enum UpgradeAttackKind { Melee, Slam, Lunge }

internal static class UpgradeCombat
{
    internal static RunPerkState Source { get; private set; }
    internal static UpgradeAttackKind Kind { get; private set; }
    internal static IDisposable Begin(RunPerkState source, UpgradeAttackKind kind) => new Scope(source,kind);
    private sealed class Scope : IDisposable
    {
        private readonly RunPerkState previous;
        private readonly UpgradeAttackKind previousKind;
        internal Scope(RunPerkState source,UpgradeAttackKind kind) { previous=Source;previousKind=Kind;Source=source;Kind=kind; }
        public void Dispose() { Source=previous;Kind=previousKind; }
    }
    internal static int Bonus => Source == null ? 0 : (Source.Has("power") ? 2 : 0) +
        (Kind == UpgradeAttackKind.Slam && Source.Has("force") ? 2 : 0) +
        (Kind == UpgradeAttackKind.Lunge && Source.Has("range") ? 2 : 0);
}

