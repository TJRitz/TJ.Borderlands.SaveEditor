// Borderlands 4 UI-wiring tests (2026-12-19): the YAML
// text-splice editor, the serial codec, account-id path
// derivation, game registration / Mods exclusion, and the
// shell wiring, all on synthetic fixtures (a fake
// SteamID64, a fake Epic id, invented YAML and serials —
// never a real account). The donated-save corpus runs
// locally only when it is present: decrypted YAML is
// re-encrypted under the synthetic id and must round-trip
// byte-identically, every item serial must round-trip
// through the codec, and a splice edit must leave the
// rest of the payload untouched. CI prints SKIP for the
// corpus so the gap stays visible.

using System;
using System.IO;
using System.Linq;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;
using TJ.Borderlands.SaveFormats;

internal static partial class Program
{
    private const string SyntheticSerial = "@UgoFqp2W6@h3yKHL8A(p)<vAS";

    private const string SyntheticCharacterYaml =
        "state: \n" +
        "  char_guid: 0123456789ABCDEF0123456789ABCDEF\n" +
        "  class: Char_DarkSiren\n" +
        "  char_name: Synthetic Hunter\n" +
        "  player_difficulty: Normal\n" +
        "  true_mode: false\n" +
        "  highest_unlocked_mayhem_level: 7\n" +
        "  experience: \n" +
        "  - type: Character\n" +
        "    level: 51\n" +
        "    points: 3800063\n" +
        "  - type: Specialization\n" +
        "    level: 77\n" +
        "    points: 15548753\n" +
        "  inventory: \n" +
        "    items: \n" +
        "      backpack: \n" +
        "        slot_0: \n" +
        "          serial: '" + SyntheticSerial + "'\n" +
        "          flags: 1\n" +
        "    equipped_inventory: \n" +
        "      equipped: \n" +
        "        slot_5: \n" +
        "        - serial: '" + SyntheticSerial + "'\n" +
        "          flags: 1\n" +
        "    active_slot: 1\n" +
        "  currencies: \n" +
        "    cash: 30182233\n" +
        "    eridium: 44172\n" +
        "  ammo: \n" +
        "    pistol: 647\n" +
        "  checkpoint_name: World_P.FT_Synthetic\n" +
        "  world_region_name: KairosGeneric\n" +
        "  lostloot: \n" +
        "    items: \n" +
        "    - serial: '" + SyntheticSerial + "'\n" +
        "      in_machine: true\n" +
        "globals: \n" +
        "  vault_hunter_level: 5\n" +
        "missions: \n" +
        "save_game_header: \n" +
        "  guid: FEDCBA9876543210FEDCBA9876543210\n" +
        "  original_platform: STEAM\n" +
        "pips: \n";

    private const string SyntheticBl4ProfileYaml =
        "inputprefs: \n" +
        "ui: \n" +
        "domains: \n" +
        "  local: \n" +
        "    shared: \n" +
        "      currencies: \n" +
        "        vaultcard01_tokens: 413\n" +
        "        vaultcard02_tokens: 179\n" +
        "      experience: \n" +
        "      - type: VaultCard01_Experience\n" +
        "        level: 169\n" +
        "        points: 3996269\n" +
        "      - type: VaultCard02_Experience\n" +
        "        level: 239\n" +
        "        points: 8612825\n" +
        "      inventory: \n" +
        "        items: \n" +
        "          bank: \n" +
        "            slot_0: \n" +
        "              serial: '" + SyntheticSerial + "'\n" +
        "              state_flags: 513\n" +
        "save_game_header: \n" +
        "pips: \n";

    private static void RunBl4Tests()
    {
        RunBl4YamlTests();
        RunBl4SerialTests();
        RunBl4ItemEditTests();
        RunBl4AccountTests();
        RunBl4PanelTests();
        RunBl4RegistrationTests();
        RunBl4WiringStaticTests();
        RunBl4WeaponNameTests();
        RunBl4CorpusTests();
    }

    private static System.Collections.Generic.List<Oak2ItemPart> Bl4Parts(
        params long[] ids)
    {
        var parts = new System.Collections.Generic.List<Oak2ItemPart>();
        foreach (var id in ids)
        {
            parts.Add(new Oak2ItemPart { PartId = id });
        }
        return parts;
    }

    private static void RunBl4WeaponNameTests()
    {
        // Named legendary component suppresses prefixes and
        // is the whole name (root 2, comp 54 = Zipper).
        Check(Oak2WeaponStats.FullName(2, Bl4Parts(54, 8, 42)) == "Zipper",
            "BL4 weapon name: named legendary keeps its own name alone");
        // Barrel title from barrel part (root 2, barrel 8).
        Check(Oak2WeaponStats.Title(2, Bl4Parts(95, 8)) == "Bonn-91",
            "BL4 weapon name: barrel title resolves from the barrel part");
        // Stat points sum from parts (root 2 grip 42 = Damage +1).
        var points = Oak2WeaponStats.StatPoints(2, Bl4Parts(42, 42, 43));
        Check(points.ContainsKey("Damage") && points["Damage"] == 2 &&
              points.ContainsKey("FireRate") && points["FireRate"] == 1,
            "BL4 weapon stats: part stat points sum, stacked parts included");
        // Ratios move with points and rarity; inverted stats
        // move below 1.0.
        var ratios = Oak2WeaponStats.StatRatios(
            2, Bl4Parts(42, 42, 44), "Common");
        Check(ratios["Damage"] > 1.0 && ratios["ReloadSpeed"] < 1.0,
            "BL4 weapon stats: ratios rise for damage and fall for reload time");
        // Full generated name carries the barrel title and
        // never invents a word for an unknown root.
        var full = Oak2WeaponStats.FullName(2, Bl4Parts(95, 8, 42));
        Check(full != null && full.EndsWith("Bonn-91") &&
              Oak2WeaponStats.FullName(9999, Bl4Parts(1)) == null,
            "BL4 weapon name: generated name ends with the barrel title, unknown roots stay blank");
        // Card stats: moved stats appear, unmoved stay out.
        var card = Oak2WeaponStats.CardStats(
            2, Bl4Parts(95, 8, 42), "Common");
        Check(card.Exists(s => s.Label == "Damage") &&
              card.Exists(s => s.Label == "Critical Damage") == false,
            "BL4 card stats: moved stats listed, unmoved stats omitted");
    }

    private static void RunBl4YamlTests()
    {
        var yaml = SyntheticCharacterYaml;
        Check(Oak2Yaml.GetScalar(yaml, "state", "char_name") == "Synthetic Hunter",
            "BL4 YAML: character name reads from state");
        Check(Oak2Yaml.GetScalar(yaml, "state", "currencies", "cash") == "30182233",
            "BL4 YAML: cash reads from state.currencies");
        Check(Oak2Yaml.GetListEntryScalar(yaml, "Character", "level", "state", "experience") == "51" &&
              Oak2Yaml.GetListEntryScalar(yaml, "Specialization", "points", "state", "experience") == "15548753",
            "BL4 YAML: experience entries read by type");
        Check(Oak2Yaml.GetScalar(yaml, "state", "no_such_field") == null &&
              Oak2Yaml.HasPath(yaml, "state", "no_such_field") == false,
            "BL4 YAML: absent field reads as absent, never invented");

        // A splice changes one value token and nothing else.
        var edited = Oak2Yaml.SetScalar(yaml, "999", "state", "currencies", "cash");
        Check(edited != yaml &&
              Oak2Yaml.GetScalar(edited, "state", "currencies", "cash") == "999" &&
              edited.Replace("cash: 999", "cash: 30182233") == yaml,
            "BL4 YAML: cash splice touches only the cash line");
        Check(Oak2Yaml.SetScalar(yaml, "30182233", "state", "currencies", "cash") == yaml,
            "BL4 YAML: setting the stored value is a byte-identical no-op");
        Check(Oak2Yaml.SetScalar(yaml, "5", "state", "no_such_field") == yaml,
            "BL4 YAML: splicing an absent field invents nothing");

        var levelEdited = Oak2Yaml.SetListEntryScalar(
            yaml, "Character", "level", "52", "state", "experience");
        Check(Oak2Yaml.GetListEntryScalar(levelEdited, "Character", "level", "state", "experience") == "52" &&
              Oak2Yaml.GetListEntryScalar(levelEdited, "Specialization", "level", "state", "experience") == "77",
            "BL4 YAML: list-entry splice hits only the named entry");

        // Quoting and spacing survive a splice.
        var quoted = Oak2Yaml.SetScalar(yaml, "Renamed Hunter", "state", "char_name");
        Check(quoted.Contains("char_name: Renamed Hunter\n"),
            "BL4 YAML: name splice keeps the line shape");
        var serials = Oak2Yaml.EnumerateSerials(yaml);
        Check(serials.Count == 3 &&
              serials[0].Container == "Backpack" && serials[0].Slot == "slot_0" &&
              serials[1].Container == "Equipped" && serials[1].Slot == "slot_5" &&
              serials[2].Container == "Lost Loot",
            "BL4 YAML: serials enumerate with container and slot labels");
        var serialEdited = Oak2Yaml.SetSerial(yaml, 1, SyntheticSerial + "0");
        Check(serialEdited.Contains("serial: '" + SyntheticSerial + "0'") &&
              Oak2Yaml.EnumerateSerials(serialEdited)[0].Serial == SyntheticSerial,
            "BL4 YAML: serial splice keeps quoting and hits one slot");

        var profile = SyntheticBl4ProfileYaml;
        Check(Oak2Yaml.GetScalar(profile, "domains", "local", "shared", "currencies", "vaultcard01_tokens") == "413" &&
              Oak2Yaml.GetListEntryScalar(profile, "VaultCard02_Experience", "level", "domains", "local", "shared", "experience") == "239",
            "BL4 YAML: profile vault tokens and experience read");
        var bank = Oak2Yaml.EnumerateSerials(profile);
        Check(bank.Count == 1 && bank[0].Container == "Bank" && bank[0].Slot == "slot_0",
            "BL4 YAML: bank serial enumerates from the profile");
    }

    private static void RunBl4SerialTests()
    {
        string error;
        Check(Oak2Serial.TryValidate(SyntheticSerial, out error) == true,
            "BL4 serial: synthetic serial round-trips through the codec");
        Check(Oak2Serial.DecodeToText(SyntheticSerial) ==
              "1, 2| 50 {12} {34:5} {56:[7 9]} \"test\"|",
            "BL4 serial: decoded token text matches the stored tokens");
        var tokens = Oak2Serial.Decode(SyntheticSerial);
        Check(Oak2Serial.Encode(tokens) == SyntheticSerial,
            "BL4 serial: decode then encode is byte-identical");
        Check(Oak2Serial.TryValidate("", out error) == false && error != null,
            "BL4 serial: empty serial refused plainly");
        Check(Oak2Serial.TryValidate("@U!!!not a serial!!!", out error) == false,
            "BL4 serial: garbage serial refused, never written");
        Check(Oak2Serial.TryValidate(SyntheticSerial.Substring(0, 10), out error) == false,
            "BL4 serial: truncated serial refused by round-trip");
    }


    // Synthetic item in the donated-corpus header shape:
    // type id, 0, 1, level, then plain / value / list parts
    // and a stored text token. Invented ids throughout.
    private static string SyntheticBl4ItemSerial()
    {
        var tokens = new System.Collections.Generic.List<Oak2SerialToken>
        {
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarBit, Value = 292 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator2 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarInt, Value = 0 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator2 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarInt, Value = 1 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator2 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarInt, Value = 50 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator1 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarInt, Value = 2 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator2 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarInt, Value = 1234 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator1 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator1 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Part, PartKind = Oak2SerialPartKind.None, PartIndex = 8 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Part, PartKind = Oak2SerialPartKind.Integer, PartIndex = 247, PartValue = 76 },
            new Oak2SerialToken
            {
                Kind = Oak2SerialTokenKind.Part,
                PartKind = Oak2SerialPartKind.List,
                PartIndex = 243,
                PartValues = new System.Collections.Generic.List<Oak2SerialPartValue>
                {
                    new Oak2SerialPartValue { IsVarBit = false, Value = 84 },
                    new Oak2SerialPartValue { IsVarBit = true, Value = 200 },
                },
            },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Text, Text = "Cosmetics_Weapon_Synthetic" },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator1 },
            new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator1 },
        };
        return Oak2Serial.Encode(tokens);
    }

    private static void RunBl4ItemEditTests()
    {
        var serial = SyntheticBl4ItemSerial();
        Oak2Item item;
        string error;
        Check(Oak2Item.TryParse(serial, out item, out error) == true &&
              item.HasHeader && item.TypeId == 292 && item.Level == 50 &&
              item.Parts.Count == 3 && item.Texts.Count == 1,
            "BL4 item: header type id, level, parts and stored text decode in plain terms");
        Check(item.Rarity == "Legendary" && item.DisplayName == null &&
              item.SummaryText.Contains("Legendary Tediore Enhancement") &&
              Oak2PartNames.DisplayName(2, 54) == "Zipper" &&
              Oak2PartNames.RarityName(2, 54) == "Legendary" &&
              Oak2PartNames.RarityName(3, 9999) == null,
            "BL4 item: rarity and named legendary display name come from the rarity component");
        Check(Oak2PartNames.GeneratedName(292,
                  new System.Collections.Generic.List<Oak2ItemPart>
                  {
                      new Oak2ItemPart { PartId = 2 },
                      new Oak2ItemPart { PartId = 3 },
                      new Oak2ItemPart
                      {
                          PartId = 247,
                          Kind = Oak2SerialPartKind.List,
                          Values = new System.Collections.Generic
                              .List<Oak2SerialPartValue>
                          {
                              new Oak2SerialPartValue { Value = 91 },
                              new Oak2SerialPartValue { Value = 180 },
                          },
                      },
                  }) == "Vindictive Quencher" &&
              Oak2PartNames.GeneratedName(300,
                  new System.Collections.Generic.List<Oak2ItemPart>
                  {
                      new Oak2ItemPart
                      {
                          PartId = 248,
                          Kind = Oak2SerialPartKind.List,
                          Values = new System.Collections.Generic
                              .List<Oak2SerialPartValue>
                          {
                              new Oak2SerialPartValue { Value = 11 },
                          },
                      },
                      new Oak2ItemPart
                      {
                          PartId = 246,
                          Kind = Oak2SerialPartKind.List,
                          Values = new System.Collections.Generic
                              .List<Oak2SerialPartValue>
                          {
                              new Oak2SerialPartValue { Value = 57 },
                          },
                      },
                  }) == "Nova Emollient" &&
              Oak2PartNames.GeneratedName(2,
                  new System.Collections.Generic.List<Oak2ItemPart>
                  {
                      new Oak2ItemPart { PartId = 68 },
                      new Oak2ItemPart { PartId = 14 },
                  }) == "Ricocheting" &&
              Oak2PartNames.GeneratedName(3,
                  new System.Collections.Generic.List<Oak2ItemPart>
                  {
                      new Oak2ItemPart { PartId = 7 },
                  }) == null,
            "BL4 item: generated shield, enhancement, and licensed-part gun prefix names come from the parts");
        Check(item.SummaryText.Contains("Tediore Enhancement") &&
              item.SummaryText.Contains("Level 50") &&
              item.SummaryText.Contains("3 Parts"),
            "BL4 item: summary names the plain item type and level");
        Check(item.Parts[0].Name != null &&
              item.Parts[1].Name != null &&
              item.Parts[1].Name.StartsWith("Enhancement: ") &&
              item.Parts[2].Name != null &&
              item.Parts[2].Name.StartsWith("Repair Kit: "),
            "BL4 item: parts carry plain names, nested category references included");
        Check(Oak2PartNames.TypeName(3) == "Jakobs Pistol" &&
              Oak2PartNames.RawPartName(3, 7) == "part_barrel_01" &&
              Oak2PartNames.Pretty("part_barrel_01") == "Barrel 01" &&
              Oak2PartNames.RawPartName(3, 9999) == null,
            "BL4 part names: category and part tables resolve, unknown ids stay unnamed");

        string edited;
        Check(item.TrySetLevel(70, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var levelled, out error) == true &&
              levelled.Level == 70 && levelled.Parts.Count == 3,
            "BL4 item: level edit re-decodes with the new level, parts untouched");
        Check(item.TrySetLevel(0, out edited, out error) == false && edited == null && error != null,
            "BL4 item: level below range refused plainly, nothing written");
        Check(item.TrySetLevel(101, out edited, out error) == false && edited == null,
            "BL4 item: level above range refused plainly, never clamped");

        Check(item.TryReplacePart(0, 42, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var replaced, out error) == true &&
              replaced.Parts[0].PartId == 42 && replaced.Parts[1].PartId == 247,
            "BL4 item: part replace re-decodes with the new part id only");
        Check(item.TryReplacePart(0, 65536, out edited, out error) == false && edited == null,
            "BL4 item: part id past the stored field refused plainly");
        Check(item.TryReplacePart(9, 42, out edited, out error) == false && edited == null,
            "BL4 item: replacing a part slot that does not exist refused");

        Check(item.TrySetPartValue(1, 99, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var valued, out error) == true &&
              valued.Parts[1].Value == 99,
            "BL4 item: part value edit re-decodes with the new value");
        Check(item.TrySetPartValue(0, 99, out edited, out error) == false && edited == null,
            "BL4 item: value edit on a plain part refused plainly");
        Check(item.TrySetPartListValue(2, 1, 201, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var listed, out error) == true &&
              listed.Parts[2].Values[1].Value == 201 &&
              listed.Parts[2].Values[0].Value == 84,
            "BL4 item: part list value edit re-decodes, siblings untouched");

        Check(item.TryAddPart(15, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var added, out error) == true &&
              added.Parts.Count == 4 && added.Parts[3].PartId == 15 &&
              added.Level == 50,
            "BL4 item: added plain part re-decodes in the part block");
        Check(item.TryRemovePart(1, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var removed, out error) == true &&
              removed.Parts.Count == 2 && removed.Parts[1].PartId == 243,
            "BL4 item: removed part re-decodes with the rest intact");
        Check(item.TryRemovePart(3, out edited, out error) == false && edited == null,
            "BL4 item: removing a part slot that does not exist refused");

        // A serial without the proven header shape still
        // edits parts, but level is never guessed at.
        Oak2Item bare;
        Check(Oak2Item.TryParse(SyntheticSerial, out bare, out error) == true &&
              bare.HasHeader == false && bare.Parts.Count == 3,
            "BL4 item: unrecognised header still decodes its parts honestly");
        Check(bare.TrySetLevel(50, out edited, out error) == false && edited == null,
            "BL4 item: level edit without a proven header refused, never guessed");
        Check(bare.TryReplacePart(0, 13, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var bareEdited, out error) == true &&
              bareEdited.Parts[0].PartId == 13,
            "BL4 item: part edit works without a proven header");
        Check(Oak2Item.TryParse("@U!!!not a serial!!!", out bare, out error) == false && bare == null,
            "BL4 item: garbage serial refused at parse, preserved as stored");

        // Hybrid stacking: no editor limit. A thousand
        // added copies and a hundred duplicates of a
        // value-carrying part round-trip exactly; the game
        // decides what it accepts in game.
        Check(item.TryAddParts(15, 1000, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var stacked, out error) == true &&
              stacked.Parts.Count == 1003 &&
              stacked.Parts[1002].PartId == 15,
            "BL4 item: 1000 stacked plain parts re-decode, no editor limit");
        Check(item.TryDuplicatePart(1, 100, out edited, out error) == true &&
              Oak2Item.TryParse(edited, out var duplicated, out error) == true &&
              duplicated.Parts.Count == 103 &&
              duplicated.Parts[1].PartId == 247 &&
              duplicated.Parts[100].PartId == 247 &&
              duplicated.Parts[100].Value == duplicated.Parts[1].Value,
            "BL4 item: 100 duplicates of a value part keep id and value");
        Check(item.TryAddParts(15, 0, out edited, out error) == false &&
              edited == null,
            "BL4 item: stack count below 1 refused plainly");
    }

    private static void RunBl4AccountTests()
    {
        Oak2Account account;
        var steamPath = @"C:\Users\Synthetic\Documents\My Games\Borderlands 4\Saved\SaveGames\" +
                        FakeSteamId + @"\Profiles\client\1.sav";
        Check(Oak2Account.TryFromPath(steamPath, out account) == true &&
              account.Kind == Oak2AccountKind.Steam,
            "BL4 account: Steam id derives from the SaveGames folder");
        var opened = account.Open(
            Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId).Serialize());
        Check(opened.IsCharacter == true && opened.YamlText == SyntheticCharacterYaml,
            "BL4 account: path-derived key opens the save it names");
        Check(account.ToString().Contains(FakeSteamId.ToString()) == false &&
              Oak2Account.MaskPath(steamPath).Contains(FakeSteamId.ToString()) == false &&
              Oak2Account.MaskPath(steamPath).Contains("<account>") == true,
            "BL4 account: id never appears in ToString or a masked path");

        var epicPath = @"C:\Users\Synthetic\Documents\My Games\Borderlands 4\Saved\SaveGames\" +
                       FakeEpicId + @"\Profiles\profile.sav";
        Check(Oak2Account.TryFromPath(epicPath, out account) == true &&
              account.Kind == Oak2AccountKind.Epic,
            "BL4 account: Epic id derives from the SaveGames folder");
        Check(account.Open(
                  Oak2SaveFile.CreateFromYamlEpic(SyntheticBl4ProfileYaml, FakeEpicId).Serialize())
                  .IsProfile == true,
            "BL4 account: Epic path-derived key opens the profile");

        Check(Oak2Account.TryFromPath(@"C:\Downloads\1.sav", out account) == false,
            "BL4 account: a copied save carries no folder id");
        Check(Oak2Account.TryParse(FakeSteamId.ToString(), out account) == true &&
              account.Kind == Oak2AccountKind.Steam &&
              Oak2Account.TryParse(FakeEpicId, out account) == true &&
              account.Kind == Oak2AccountKind.Epic &&
              Oak2Account.TryParse("not-an-id", out account) == false,
            "BL4 account: typed Steam and Epic ids parse, garbage does not");
    }


    private static void RunBl4PanelTests()
    {
        var save = Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId);
        var character = new TJ.Borderlands.SaveEdit.Bl4CharacterViewModel();
        var inventory = new TJ.Borderlands.SaveEdit.Bl4InventoryViewModel();
        var progress = new TJ.Borderlands.SaveEdit.Bl4ProgressViewModel();
        character.ImportData(save);
        inventory.ImportData(save);
        progress.ImportData(save);
        Check(character.CharacterName == "Synthetic Hunter" &&
              character.ClassText == "Dark Siren" &&
              character.Level == 51 && character.Cash == 30182233 &&
              character.AmmoPistol == 647,
            "BL4 panels: character panel imports name, class, level, cash, ammo");
        Check(character.CapWarningText.Contains("past the Level 50 cap"),
            "BL4 panels: level past the known cap warns, never blocks");
        Check(inventory.SerialRows.Count == 3 &&
              inventory.SerialRows[0].DecodedText.Contains("{12}"),
            "BL4 panels: inventory lists item serials decoded");
        Check(progress.Difficulty == "Normal" && progress.MayhemLevel == 7 &&
              progress.VaultHunterLevel == 5,
            "BL4 panels: progress imports difficulty and levels");

        // Untouched export is a byte-identical no-op (the
        // dirty guard's baseline depends on it).
        var untouched = Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId);
        character.ExportData(untouched);
        inventory.ExportData(untouched);
        progress.ExportData(untouched);
        Check(untouched.YamlText == SyntheticCharacterYaml && untouched.IsEdited == false,
            "BL4 panels: untouched export leaves the payload byte-identical");

        // Edited export splices only the changed fields.
        character.Cash = 999;
        character.CharacterName = "Renamed Hunter";
        progress.MayhemLevel = 9;
        var edited = Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId);
        character.ExportData(edited);
        progress.ExportData(edited);
        Check(Oak2Yaml.GetScalar(edited.YamlText, "state", "currencies", "cash") == "999" &&
              Oak2Yaml.GetScalar(edited.YamlText, "state", "char_name") == "Renamed Hunter" &&
              Oak2Yaml.GetScalar(edited.YamlText, "state", "highest_unlocked_mayhem_level") == "9" &&
              Oak2Yaml.GetScalar(edited.YamlText, "state", "currencies", "eridium") == "44172",
            "BL4 panels: edited export splices changed fields only");
        var reparsed = Oak2SaveFile.Deserialize(edited.Serialize(), FakeSteamId);
        Check(reparsed.YamlText == edited.YamlText,
            "BL4 panels: edited save re-encrypts and reparses verbatim");

        // A garbage serial edit is refused before writing.
        inventory.SerialRows[0].Serial = "@Ugarbage!!";
        bool refused = false;
        try
        {
            inventory.ExportData(
                Oak2SaveFile.CreateFromYaml(SyntheticCharacterYaml, FakeSteamId));
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        Check(refused,
            "BL4 panels: a serial that does not round-trip is refused plainly");
    }

    private static void RunBl4RegistrationTests()
    {
        var kinds = GameModules.All.Select(m => m.Kind).ToList();
        Check(kinds.Count == 6 && kinds[kinds.Count - 1] == GameKind.Borderlands4,
            "BL4: module registers last in release-date order");
        var module = GameModules.For(GameKind.Borderlands4);
        Check(module.DisplayName == "Borderlands 4" &&
              module.CodePrefix == "BL4(" &&
              module.SaveFolderName == "Borderlands 4" &&
              module.SteamAppId == "1285190" &&
              module.HasGearStats == false,
            "BL4: module names the game, code prefix, folder and app id");
        Check(GameInfoSet.Load(GameKind.Borderlands4).PlayerClasses.Items.Count() == 0,
            "BL4: GameInfo load is the deliberate empty set");

        // Mods exclusion: byte-patch APIs refuse BL4 loudly
        // instead of falling through to the BL2 profile.
        bool refused = false;
        try
        {
            TJ.Borderlands.SaveEdit.GamePatcher.FindGameExe(GameKind.Borderlands4);
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        Check(refused,
            "BL4: GamePatcher refuses Borderlands 4 instead of using BL2 patches");
    }

    private static void RunBl4WiringStaticTests()
    {
        var root = RepoPaths.SaveEditRoot;
        var shell = File.ReadAllText(root + "/ShellViewModel.cs");
        var shellView = File.ReadAllText(root + "/ShellView.xaml");
        var library = File.ReadAllText(root + "/Helpers/SaveLibrary.cs");
        var mods = File.ReadAllText(root + "/Tabs/ModsViewModel.cs");
        Check(shellView.Contains("<ComboBoxItem Content=\"Borderlands 4\" />"),
            "BL4 wiring: game picker lists Borderlands 4 last");
        Check(shell.Contains("Bl4CharacterSection") &&
              shell.Contains("TryOpenBl4Save") &&
              shell.Contains("WriteBl4SaveFlow") &&
              shell.Contains("ReloadBl4Save") &&
              shell.Contains("ConfirmDiscardProfileChanges") &&
              shell.Contains("_Bl4ProfileSection.Profile.ConfirmDiscardProfileChanges"),
            "BL4 wiring: shell opens, writes, reloads and guards the profile");
        Check(library.Contains("Bl4SaveDescriber") &&
              library.Contains("TryFromPath"),
            "BL4 wiring: Save Library describer derives the account from the folder");
        Check(mods.Contains("GameKind.Borderlands4") &&
              mods.Contains("IsOakModsGame"),
            "BL4 wiring: Mods section excludes Borderlands 4 with BL3/Wonderlands");
        foreach (var section in new[] { "Character", "Inventory", "Progress", "Profile" })
        {
            Check(File.Exists(root + "/Tabs/Bl4" + section + "View.xaml") &&
                  File.Exists(root + "/Tabs/Bl4" + section + "SectionView.xaml") &&
                  File.Exists(root + "/Tabs/Bl4" + section + "ViewModel.cs"),
                "BL4 wiring: " + section + " section, panel and view exist");
        }
    }

    private static void RunBl4CorpusTests()
    {
        var corpus = RepoPaths.LocalFixture("bl4-saves");
        var yamlFiles = Directory.Exists(corpus) == true
            ? Directory.GetFiles(corpus, "*.yaml", SearchOption.AllDirectories)
            : new string[0];
        if (yamlFiles.Length == 0)
        {
            Skip("BL4 donor corpus round-trips",
                "donated saves are local-only and absent here");
            return;
        }

        int characters = 0;
        int profiles = 0;
        int serials = 0;
        int serialFailures = 0;
        bool roundTrips = true;
        bool spliceClean = true;
        foreach (var file in yamlFiles)
        {
            var yaml = File.ReadAllText(file);
            var kind = Oak2SaveFile.DetectKind(yaml);
            if (kind == Oak2SaveKind.Unknown)
            {
                continue;
            }
            if (kind == Oak2SaveKind.Character) { characters++; } else { profiles++; }

            // Re-encrypt under the synthetic id: the edited
            // writer shape must reproduce itself byte for
            // byte and the YAML must survive verbatim.
            var created = Oak2SaveFile.CreateFromYaml(yaml, FakeSteamId);
            var bytes = created.Serialize();
            var reopened = Oak2SaveFile.Deserialize(bytes, FakeSteamId);
            if (reopened.YamlText != yaml ||
                BytesSame(reopened.Serialize(), bytes) == false ||
                reopened.Kind != kind)
            {
                roundTrips = false;
            }

            foreach (var slot in Oak2Yaml.EnumerateSerials(yaml))
            {
                if (slot.Container == "Activities")
                {
                    continue;
                }
                serials++;
                string error;
                if (Oak2Serial.TryValidate(slot.Serial, out error) == false)
                {
                    serialFailures++;
                }
            }

            // A no-op splice of a stored value must leave
            // the whole payload untouched.
            var cash = Oak2Yaml.GetScalar(yaml, "state", "currencies", "cash");
            if (cash != null &&
                Oak2Yaml.SetScalar(yaml, cash, "state", "currencies", "cash") != yaml)
            {
                spliceClean = false;
            }
        }

        Check(characters > 0 && profiles > 0,
            "BL4 corpus: donated characters and profiles are present (" +
            characters + " character(s), " + profiles + " profile(s))");
        Check(roundTrips,
            "BL4 corpus: every donated payload re-encrypts and round-trips verbatim");
        Check(serials > 0 && serialFailures == 0,
            "BL4 corpus: all " + serials + " item serials round-trip through the codec");
        Check(spliceClean,
            "BL4 corpus: no-op splices leave donated payloads byte-identical");
    }
}
