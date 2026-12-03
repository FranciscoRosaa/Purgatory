using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal readonly struct CharacterProfile
{
    internal readonly string Name;
    internal readonly int Pants, Shoes, Nose, Eyes, Hair, Shirt, Mouth;
    internal const int ClothingChoices = 4;
    internal const int FeatureChoices = 6;
    internal const int AppearanceCount = ClothingChoices * ClothingChoices * ClothingChoices *
        FeatureChoices * FeatureChoices * FeatureChoices * FeatureChoices;

    internal CharacterProfile(string name, int pants = 1, int shoes = 1, int nose = 1, int eyes = 1, int hair = 1,
        int shirt = 1, int mouth = 1)
    {
        Name = name;
        Pants = Mathf.Clamp(pants, 0, ClothingChoices - 1);
        Shoes = Mathf.Clamp(shoes, 0, ClothingChoices - 1);
        Nose = Mathf.Clamp(nose, 0, FeatureChoices - 1);
        Eyes = Mathf.Clamp(eyes, 0, FeatureChoices - 1);
        Hair = Mathf.Clamp(hair, 0, FeatureChoices - 1);
        Shirt = Mathf.Clamp(shirt, 0, ClothingChoices - 1);
        Mouth = Mathf.Clamp(mouth, 0, FeatureChoices - 1);
    }

    internal uint Appearance => (uint)(Pants + ClothingChoices * (Shoes + ClothingChoices *
        (Shirt + ClothingChoices * (Nose + FeatureChoices * (Eyes + FeatureChoices *
        (Hair + FeatureChoices * Mouth))))));

    internal static CharacterProfile FromAppearance(string name, uint appearance)
    {
        if (appearance >= AppearanceCount) throw new ArgumentOutOfRangeException(nameof(appearance));
        int value = (int)appearance;
        int pants = ReadChoice(ref value, ClothingChoices);
        int shoes = ReadChoice(ref value, ClothingChoices);
        int shirt = ReadChoice(ref value, ClothingChoices);
        int nose = ReadChoice(ref value, FeatureChoices);
        int eyes = ReadChoice(ref value, FeatureChoices);
        int hair = ReadChoice(ref value, FeatureChoices);
        return new CharacterProfile(name, pants, shoes, nose, eyes, hair, shirt, value);
    }

    private static int ReadChoice(ref int appearance, int count)
    {
        int choice = appearance % count;
        appearance /= count;
        return choice;
    }

    // The original co-op format represents each equipped part with a single bit.
    internal byte LegacyAppearance => (byte)((Pants == 0 ? 1 : 0) | (Shoes != 0 ? 2 : 0) |
        (Nose != 0 ? 4 : 0) | (Eyes != 0 ? 8 : 0) | (Hair != 0 ? 16 : 0) |
        (Shirt == 0 ? 32 : 0) | (Mouth == 0 ? 64 : 0));

    internal static CharacterProfile FromLegacyAppearance(byte appearance)
    {
        return new CharacterProfile("", 1 - (appearance & 1), (appearance >> 1) & 1,
            (appearance >> 2) & 1, (appearance >> 3) & 1, (appearance >> 4) & 1,
            1 - ((appearance >> 5) & 1), 1 - ((appearance >> 6) & 1));
    }
}

internal static class CharacterProfiles
{
    internal const int SlotCount = 3;
    private const string Prefix = "Purgatory.Character.";
    internal static int ActiveSlot => PlayerPrefs.GetInt(Prefix + "Active", -1);
    internal static CharacterProfile Active => Load(ActiveSlot);
    internal static bool HasSlot(int slot) => slot >= 0 && slot < SlotCount &&
        PlayerPrefs.HasKey(SlotKey(slot) + "Name");

    internal static CharacterProfile Load(int slot)
    {
        if (slot < 0 || slot >= SlotCount) return new CharacterProfile("Character");
        string key = SlotKey(slot);
        return new CharacterProfile(PlayerPrefs.GetString(key + "Name", "Character"),
            PlayerPrefs.GetInt(key + "Pants", 1), PlayerPrefs.GetInt(key + "Shoes", 1),
            PlayerPrefs.GetInt(key + "Nose", 1), PlayerPrefs.GetInt(key + "Eyes", 1),
            PlayerPrefs.GetInt(key + "Hair", 1), PlayerPrefs.GetInt(key + "Shirt", 1), PlayerPrefs.GetInt(key + "Mouth", 1));
    }

    internal static void Save(int slot, CharacterProfile profile, bool activate)
    {
        if (slot < 0 || slot >= SlotCount) return;
        string key = SlotKey(slot);
        PlayerPrefs.SetString(key + "Name", profile.Name);
        PlayerPrefs.SetInt(key + "Pants", profile.Pants);
        PlayerPrefs.SetInt(key + "Shoes", profile.Shoes);
        PlayerPrefs.SetInt(key + "Nose", profile.Nose);
        PlayerPrefs.SetInt(key + "Eyes", profile.Eyes);
        PlayerPrefs.SetInt(key + "Hair", profile.Hair);
        PlayerPrefs.SetInt(key + "Shirt", profile.Shirt);
        PlayerPrefs.SetInt(key + "Mouth", profile.Mouth);
        if (activate) PlayerPrefs.SetInt(Prefix + "Active", slot);
        PlayerPrefs.Save();
    }

    private static string SlotKey(int slot) => Prefix + slot + ".";

    internal static void SaveFeature(int slot, string feature, int value)
    {
        PlayerPrefs.SetInt(SlotKey(slot) + feature, value);
        PlayerPrefs.Save();
    }

    internal static void ApplyAppearance(GameObject character, CharacterProfile profile)
    {
        if (character == null) return;
        foreach (var appearance in character.GetComponentsInChildren<CharacterAppearance>(true))
            appearance.Apply(profile.Pants, profile.Shoes, profile.Nose, profile.Eyes, profile.Hair, profile.Shirt, profile.Mouth);
    }
}

internal sealed class CharacterCustomizer : MonoBehaviour
{
    private readonly Button[] slots = new Button[CharacterProfiles.SlotCount];
    private readonly int[] choices = new int[7];
    private const int ShirtCategory = 2, MouthCategory = 3;
    private static readonly string[] PreferenceKeys = { "Shoes", "Pants", "Shirt", "Mouth", "Nose", "Eyes", "Hair" };
    private static readonly string[] Equipped = { "Leather shoes", "Medieval pants", "Linen tunic", "Neutral lips", "Classic nose", "Brown eyes & brows", "Short brown hair" };
    private static readonly string[] Unequipped = { "Barefoot", "No pants", "No shirt", "Base face", "Base face", "Base face", "Bald" };
    private CharacterWardrobe.Variant[][] variants;
    private InputField nameField;
    private Text status;
    private int slot;
    private Action<CharacterProfile> preview;
    private Action continueToMode;
    private static readonly Color32 Gold = new Color32(245, 176, 99, 255);
    private static readonly Color32 Surface = new Color32(38, 48, 62, 255);
    private static readonly Color32 Ink = new Color32(12, 17, 24, 255);
    private static readonly Color32 White = new Color32(246, 237, 221, 255);

    internal void Setup(Action<CharacterProfile> showPreview, Action back)
    {
        preview = showPreview;
        nameField = transform.Find("Character Name").GetComponent<InputField>();
        nameField.textComponent.supportRichText = false;
        status = transform.Find("Status").GetComponent<Text>();
        var catalog = CharacterWardrobe.Catalog;
        variants = new[] { catalog?.shoes, catalog?.pants, catalog?.shirts, catalog?.mouths,
            catalog?.noses, catalog?.eyes, catalog?.hair };

        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            slots[i] = transform.Find("Slot " + (i + 1)).GetComponent<Button>();
            slots[i].onClick.AddListener(() => SelectSlot(index));
        }
        for (int category = 0; category < choices.Length; category++)
        {
            int index = category;
            var row = transform.Find("Category " + index);
            var previous = row.Find("Previous").GetComponent<Button>();
            var next = row.Find("Next").GetComponent<Button>();
            previous.interactable = next.interactable = true;
            previous.onClick.AddListener(() => ChangeFeature(index, -1));
            next.onClick.AddListener(() => ChangeFeature(index, 1));
        }
        var presentation = FindAnyObjectByType<WorldMenuPresentation>();
        transform.Find("Rotate Left").GetComponent<Button>().onClick.AddListener(() => presentation.RotateCharacter(-45f));
        transform.Find("Rotate Right").GetComponent<Button>().onClick.AddListener(() => presentation.RotateCharacter(45f));
        nameField.onValueChanged.AddListener(_ => UpdatePreview());
        transform.Find("Save").GetComponent<Button>().onClick.AddListener(Save);
        transform.Find("Continue").GetComponent<Button>().onClick.AddListener(() => { Save(); continueToMode(); });
        transform.Find("Back").GetComponent<Button>().onClick.AddListener(() => back());
    }

    internal void Open(string caption, Action next)
    {
        continueToMode = next;
        gameObject.SetActive(true);
        FindAnyObjectByType<WorldMenuPresentation>().ResetCharacterRotation();
        SelectSlot(Mathf.Clamp(CharacterProfiles.ActiveSlot, 0, slots.Length - 1));
        EventSystem.current?.SetSelectedGameObject(slots[slot].gameObject);
    }

    private CharacterProfile Current()
    {
        string name = nameField.text.Trim();
        return new CharacterProfile(string.IsNullOrEmpty(name) ? "Character" : name,
            choices[1], choices[0], choices[4], choices[5], choices[6], choices[ShirtCategory], choices[MouthCategory]);
    }

    private void ChangeFeature(int category, int direction)
    {
        int count = 2 + (variants[category]?.Length ?? 0);
        choices[category] = (choices[category] + direction + count) % count;
        CharacterProfiles.SaveFeature(slot, PreferenceKeys[category], choices[category]);
        UpdatePreview();
    }

    private void SelectSlot(int index)
    {
        slot = index;
        var profile = CharacterProfiles.Load(slot);
        choices[0] = profile.Shoes;
        choices[1] = profile.Pants;
        choices[ShirtCategory] = profile.Shirt;
        choices[MouthCategory] = profile.Mouth;
        choices[4] = profile.Nose;
        choices[5] = profile.Eyes;
        choices[6] = profile.Hair;
        nameField.SetTextWithoutNotify(CharacterProfiles.HasSlot(slot) ? profile.Name : "");
        RefreshSlots();
        UpdatePreview();
        status.text = "Choose your clothing and features.\nChanges preview instantly.";
    }

    private void Save()
    {
        CharacterProfiles.Save(slot, Current(), true);
        RefreshSlots();
        status.text = "Character saved to slot " + (slot + 1) + ".";
    }

    private void RefreshSlots()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var label = slots[i].GetComponentInChildren<Text>();
            string name = CharacterProfiles.HasSlot(i) ? CharacterProfiles.Load(i).Name : "Empty";
            if (name.Length > 7) name = name.Substring(0, 7) + "...";
            label.supportRichText = false;
            label.text = (i + 1) + " / " + name;
            label.fontSize = 15;
            label.color = i == slot ? Ink : White;
            slots[i].image.color = i == slot ? Gold : Surface;
        }
    }

    private void UpdatePreview()
    {
        for (int category = 0; category < choices.Length; category++)
        {
            int choice = choices[category];
            var variant = CharacterWardrobe.For(variants[category], choice);
            transform.Find("Category " + category + "/Value").GetComponent<Text>().text =
                choice != 0 ? variant?.label ?? Equipped[category] : Unequipped[category];
        }
        preview(Current());
    }
}
