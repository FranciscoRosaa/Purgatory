using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class PerkDefinition
{
    public string id, name, rarity, family, description;
    public string[] prerequisites;
    public bool special;
    public int sourceRow;
}

[Serializable]
public sealed class PerkCatalog
{
    public string source;
    public PerkDefinition[] perks;
    private static PerkCatalog loaded;
    public static PerkCatalog Current
    {
        get
        {
            if (loaded != null) return loaded;
            var asset = Resources.Load<TextAsset>("Upgrades/PurgatoryUpgrades");
            if (asset == null) throw new InvalidOperationException("Missing upgrade catalog.");
            var catalog = JsonUtility.FromJson<PerkCatalog>(asset.text.TrimStart('\uFEFF'));
            var ids = new HashSet<string>();
            foreach (var perk in catalog.perks)
                if (string.IsNullOrEmpty(perk.id) || !ids.Add(perk.id))
                    throw new InvalidOperationException("Duplicate or empty perk ID.");
            foreach (var perk in catalog.perks)
                foreach (var prerequisite in perk.prerequisites)
                    if (!ids.Contains(prerequisite)) throw new InvalidOperationException("Unknown prerequisite: " + prerequisite);
            loaded = catalog;
            return loaded;
        }
    }
    public PerkDefinition Find(string id) => Array.Find(perks, p => p.id == id);
    public int IndexOf(string id) => Array.FindIndex(perks, p => p.id == id);
}

/// <summary>Run-only upgrades. Acquisition history and the active special are separate.</summary>
public sealed class RunPerkState
{
    internal UpgradeRuntime Runtime { get; } = new UpgradeRuntime();
    private readonly HashSet<string> owned = new HashSet<string>();
    private readonly HashSet<string> blocked = new HashSet<string>();
    public IReadOnlyCollection<string> Blocked => blocked;
    public bool IsBlocked(string id) => blocked.Contains(id);
    public IReadOnlyCollection<string> Owned => owned;
    public string ActiveSpecial { get; private set; } = "";
    public string Selected { get; private set; } = "";
    public string[] Choices { get; private set; } = Array.Empty<string>();
    public int OfferRound { get; private set; }
    public bool OfferOpen { get; private set; }
    public bool BlockUsed { get; private set; }
    public uint Revision { get; private set; }
    public event Action<PerkDefinition> Acquired;
    public bool Owns(string id) => owned.Contains(id);
    public bool Has(string id)
    {
        var perk = PerkCatalog.Current.Find(id);
        return perk != null && (perk.special ? ActiveSpecial == id : owned.Contains(id));
    }
    public bool Eligible(PerkDefinition perk)
    {
        if (owned.Contains(perk.id) || blocked.Contains(perk.id)) return false;
        foreach (var required in perk.prerequisites) if (!owned.Contains(required)) return false;
        return true;
    }
    public void OpenOffer(int round)
    {
        if (round <= OfferRound) return;
        // Resolve an earlier offer before opening another; never lose a reward.
        FinishOffer();
        OfferRound = round;
        OfferOpen = true;
        BlockUsed = false;
        Selected = "";
        var pool = new List<string>();
        foreach (var perk in PerkCatalog.Current.perks)
            if (Eligible(perk)) pool.Add(perk.id);
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        Choices = pool.GetRange(0, Mathf.Min(6, pool.Count)).ToArray();
        Revision++;
    }
    public bool TryChoose(string id)
    {
        if (!OfferOpen || Selected.Length > 0 || Array.IndexOf(Choices, id) < 0) return false;
        var definition = PerkCatalog.Current.Find(id);
        if (definition == null || !Eligible(definition)) return false;
        owned.Add(id);
        if (definition.special)
        {
            ActiveSpecial = id;Runtime.ParryUntil=0f;
            Runtime.WarCryUntil=0f;Runtime.ExhaustPending=false;
        }
        Selected = id;
        Revision++;
        Acquired?.Invoke(definition);
        return true;
    }
    public bool TryBlock(string id)
    {
        if(!OfferOpen || BlockUsed || Selected.Length>0 || Array.IndexOf(Choices,id)<0 || owned.Contains(id) || !blocked.Add(id))return false;
        BlockUsed=true;
        var remaining=new List<string>(Choices);remaining.Remove(id);Choices=remaining.ToArray();
        Revision++;return true;
    }
    internal ulong BlockedMask
    {
        get
        {
            ulong mask=0;
            for(int i=0;i<PerkCatalog.Current.perks.Length;i++)
                if(blocked.Contains(PerkCatalog.Current.perks[i].id))mask|=1UL<<i;
            return mask;
        }
    }
    internal void ApplyNetworkReplica(uint revision,ulong mask,ulong blockedMask,string special,int round,string selected,string[] choices,bool open,bool blockUsed)
    {
        if(revision<Revision)return;
        ApplyReplica(revision,mask,special,round,selected,choices,open);
        BlockUsed=blockUsed;
        for(int i=0;i<PerkCatalog.Current.perks.Length;i++)
            if((blockedMask & (1UL<<i))!=0)blocked.Add(PerkCatalog.Current.perks[i].id);
    }
    public void FinishOffer()
    {
        if (!OfferOpen) return;
        if (Selected.Length == 0 && Choices.Length > 0) TryChoose(Choices[UnityEngine.Random.Range(0, Choices.Length)]);
        OfferOpen = false;
        Revision++;
    }
    internal ulong OwnedMask
    {
        get
        {
            ulong mask = 0;
            for (int i = 0; i < PerkCatalog.Current.perks.Length; i++)
                if (owned.Contains(PerkCatalog.Current.perks[i].id)) mask |= 1UL << i;
            return mask;
        }
    }
    internal void ApplyReplica(uint revision, ulong mask, string special, int round, string selected, string[] choices, bool open)
    {
        if (revision < Revision) return;
        owned.Clear();
        blocked.Clear();
        for (int i = 0; i < PerkCatalog.Current.perks.Length; i++)
            if ((mask & (1UL << i)) != 0) owned.Add(PerkCatalog.Current.perks[i].id);
        Revision = revision;
        if(ActiveSpecial!=special){Runtime.ParryUntil=0f;Runtime.WarCryUntil=0f;Runtime.ExhaustPending=false;}
        ActiveSpecial = special;
        OfferRound = round;
        Selected = selected;
        Choices = choices;
        OfferOpen = open;
        BlockUsed = false;
    }
}
