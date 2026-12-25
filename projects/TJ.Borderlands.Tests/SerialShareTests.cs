// Item serial copy / paste tests (2026-12-24): BL3(...),
// WL(...), BL4(...) and BL1(...) share codes round-trip
// exactly, bad and wrong-game codes are refused with no
// mutation, and pasted Borderlands 4 items land as new
// backpack and bank slots in the YAML splice.

using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.Oak;
using TJ.Borderlands.SaveFormats.WillowOne;

internal static partial class Program
{
    private static void RunSerialShareTests()
    {
        // ---- Borderlands 3 / Wonderlands codes ----
        var bl3 = OakSerialCodec.CreateWeapon(GameKind.Borderlands3, 114, 30);
        byte[] bl3Serial = OakSerialCodec.EncodeEdited(bl3);
        string bl3Code = SerialShareCodes.MakeOakCode(
            GameKind.Borderlands3, bl3Serial);
        OakItemSerial[] parsed;
        string error;
        Check(bl3Code.StartsWith("BL3(") &&
              SerialShareCodes.TryParseOakCodes(
                  GameKind.Borderlands3, "here you go " + bl3Code,
                  out parsed, out error) == true &&
              parsed.Length == 1 &&
              parsed[0].BalanceIndex == bl3.BalanceIndex &&
              parsed[0].Level == 30 &&
              parsed[0].PartIndices.SequenceEqual(bl3.PartIndices) &&
              OakSerialCodec.EncodeEdited(parsed[0]).SequenceEqual(bl3Serial),
            "Serial share: BL3 code round-trips byte-identically");

        var wl = OakSerialCodec.CreateWeapon(GameKind.Wonderlands, 67, 40);
        string wlCode = SerialShareCodes.MakeOakCode(
            GameKind.Wonderlands, OakSerialCodec.EncodeEdited(wl));
        Check(SerialShareCodes.TryParseOakCodes(
                  GameKind.Wonderlands, wlCode, out parsed, out error) == true &&
              parsed[0].Level == 40,
            "Serial share: WL code round-trips");
        Check(SerialShareCodes.TryParseOakCodes(
                  GameKind.Wonderlands, bl3Code, out parsed, out error) == false &&
              parsed == null,
            "Serial share: BL3 code refused in Wonderlands (wrong game)");
        Check(SerialShareCodes.TryParseOakCodes(
                  GameKind.Borderlands3, wlCode, out parsed, out error) == false,
            "Serial share: WL code refused in Borderlands 3 (wrong game)");

        string truncated = bl3Code.Substring(0, bl3Code.Length - 6);
        Check(SerialShareCodes.TryParseOakCodes(
                  GameKind.Borderlands3, truncated, out parsed, out error) == false,
            "Serial share: truncated BL3 code refused");
        byte[] damaged = (byte[])bl3Serial.Clone();
        damaged[damaged.Length - 1] ^= 0xFF;
        Check(SerialShareCodes.TryParseOakCodes(
                  GameKind.Borderlands3,
                  SerialShareCodes.MakeOakCode(GameKind.Borderlands3, damaged),
                  out parsed, out error) == false,
            "Serial share: checksum-damaged BL3 code refused");
        bool oakMalformed = SerialShareCodes.TryParseOakCodes(
            GameKind.Borderlands3, "BL3(not base64!!)",
            out parsed, out error);
        bool oakEmpty = SerialShareCodes.TryParseOakCodes(
            GameKind.Borderlands3, "", out parsed, out error);
        Check(oakMalformed == false && oakEmpty == false,
            "Serial share: malformed and empty pastes refused");

        // Two codes in one paste both land, in order.
        Check(SerialShareCodes.TryParseOakCodes(
                  GameKind.Borderlands3, bl3Code + "\n" + bl3Code,
                  out parsed, out error) == true && parsed.Length == 2,
            "Serial share: multi-code paste parses every code");

        // ---- Borderlands 4 codes ----
        string bl4Code = SerialShareCodes.MakeBl4Code(SyntheticSerial);
        string[] serials;
        Check(bl4Code.StartsWith("BL4(") &&
              SerialShareCodes.TryParseBl4Codes(
                  bl4Code, out serials, out error) == true &&
              serials.Length == 1 && serials[0] == SyntheticSerial,
            "Serial share: BL4 code round-trips exactly");
        Check(SerialShareCodes.TryParseBl4Codes(
                  SyntheticSerial, out serials, out error) == true &&
              serials[0] == SyntheticSerial,
            "Serial share: bare BL4 serial pastes too");
        bool bl4WrongGame = SerialShareCodes.TryParseBl4Codes(
            bl3Code, out serials, out error);
        bool bl4Garbage = SerialShareCodes.TryParseBl4Codes(
            "BL4(aGVsbG8=)", out serials, out error);
        bool bl4BareGarbage = SerialShareCodes.TryParseBl4Codes(
            "@Ugarbage", out serials, out error);
        Check(bl4WrongGame == false && bl4Garbage == false &&
              bl4BareGarbage == false,
            "Serial share: wrong-game and garbage BL4 pastes refused");

        // Pasted BL4 items append as the next backpack slot,
        // cloning the stored block shape, flags reset to 1,
        // and every other byte untouched.
        string pastedYaml = Oak2Yaml.AddSerialSlot(
            SyntheticCharacterYaml, "backpack", SyntheticSerial);
        var slots = Oak2Yaml.EnumerateSerials(pastedYaml);
        Check(pastedYaml != null &&
              slots.Count(s => s.Container == "Backpack") == 2 &&
              slots.Any(s => s.Container == "Backpack" && s.Slot == "slot_1" &&
                             s.Serial == SyntheticSerial) &&
              pastedYaml.Contains("slot_0:") &&
              pastedYaml.Replace(
                  "        slot_1: \n" +
                  "          serial: '" + SyntheticSerial + "'\n" +
                  "          flags: 1\n", string.Empty) ==
                  SyntheticCharacterYaml,
            "Serial share: BL4 paste appends backpack slot_1, rest untouched");

        string pastedBank = Oak2Yaml.AddSerialSlot(
            SyntheticBl4ProfileYaml, "bank", SyntheticSerial);
        var bankSlots = Oak2Yaml.EnumerateSerials(pastedBank);
        Check(pastedBank != null &&
              bankSlots.Count(s => s.Container == "Bank") == 2 &&
              bankSlots.Any(s => s.Slot == "slot_1" &&
                                 s.Serial == SyntheticSerial) &&
              pastedBank.Contains("state_flags: 1"),
            "Serial share: BL4 paste appends bank slot_1 with plain flags");
        Check(Oak2Yaml.AddSerialSlot(
                  SyntheticCharacterYaml, "bank", SyntheticSerial) == null,
            "Serial share: missing BL4 container is never invented");

        // Export path: a pasted row validates and appends;
        // a damaged pasted row refuses the whole export.
        var rows = new ObservableCollection<Bl4SerialRow>
        {
            new Bl4SerialRow
            {
                Ordinal = -1, Container = "Backpack", Slot = "Pasted",
                Serial = SyntheticSerial, IsNew = true,
            },
        };
        string exported = Bl4SaveFields.ExportSerialRows(
            SyntheticCharacterYaml, rows, "backpack");
        Check(Oak2Yaml.EnumerateSerials(exported)
                  .Count(s => s.Container == "Backpack") == 2,
            "Serial share: pasted BL4 row exports into the backpack");
        rows[0].Serial = "@Ugarbage";
        bool refused = false;
        try
        {
            Bl4SaveFields.ExportSerialRows(
                SyntheticCharacterYaml, rows, "backpack");
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }

        Check(refused == true,
            "Serial share: damaged pasted BL4 row refuses export, save untouched");

        // ---- Borderlands 1 codes ----
        var weapon = new Bl1Weapon
        {
            Parts = new[]
            {
                "gd_weap_patrol_smg.A_Weapon.WeaponType_patrol_smg",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_patrol_smg.Body.body1",
                "gd_weap_patrol_smg.Body.body2",
                "gd_weap_patrol_smg.Grip.grip1",
                "gd_weap_patrol_smg.Mag.mag1",
                "gd_weap_patrol_smg.Barrel.barrel1",
                "gd_weap_patrol_smg.Sight.sight1",
                "gd_weap_patrol_smg.Stock.stock1",
                "gd_weap_patrol_smg.Action.action1",
                "gd_weap_patrol_smg.Accessory.acc1",
                "gd_weap_patrol_smg.Material.material1",
                "gd_weap_patrol_smg.Prefix.Prefix_None",
                "gd_weap_patrol_smg.Title.Title_None",
            },
            AmmoOrQuantity = 120,
            Quality = 4,
            LevelIndex = 32,
            EquipSlot = 2,
            Junk = 1,
            Locked = 1,
        };
        string bl1Code = SerialShareCodes.MakeBl1Code(weapon);
        Bl1Object[] bl1Items = null;
        Check(bl1Code.StartsWith("BL1(") &&
              SerialShareCodes.TryParseBl1Codes(
                  bl1Code, out bl1Items, out error) == true &&
              bl1Items.Length == 1 &&
              bl1Items[0] is Bl1Weapon &&
              ((Bl1Weapon)bl1Items[0]).Parts.SequenceEqual(weapon.Parts) &&
              bl1Items[0].AmmoOrQuantity == 120 &&
              bl1Items[0].Quality == 4 &&
              bl1Items[0].LevelRequirement == 30 &&
              bl1Items[0].EquipSlot == 0 &&
              bl1Items[0].Junk == 0 && bl1Items[0].Locked == 0,
            "Serial share: BL1 weapon code round-trips parts and level");

        var bankEntry = Bl1BankEntry.FromWeapon((Bl1Weapon)bl1Items[0]);
        Check(bankEntry.ToWeapon().Parts.SequenceEqual(weapon.Parts),
            "Serial share: pasted BL1 weapon converts into the bank exactly");

        bool bl1WrongGame = SerialShareCodes.TryParseBl1Codes(
            bl3Code, out bl1Items, out error);
        bool bl1Truncated = SerialShareCodes.TryParseBl1Codes(
            bl1Code.Substring(0, bl1Code.Length - 10),
            out bl1Items, out error);
        bool bl1Garbage = SerialShareCodes.TryParseBl1Codes(
            "BL1(aGVsbG8=)", out bl1Items, out error);
        Check(bl1WrongGame == false && bl1Truncated == false &&
              bl1Garbage == false,
            "Serial share: wrong-game, truncated and garbage BL1 pastes refused");

        // Donor corpus (local only): appending a pasted item
        // to every donated character backpack and profile
        // bank keeps every stored serial, adds exactly one,
        // and the payload still re-encrypts and reopens.
        var corpus = RepoPaths.LocalFixture("bl4-saves");
        var yamlFiles = Directory.Exists(corpus) == true
            ? Directory.GetFiles(corpus, "*.yaml", SearchOption.AllDirectories)
            : new string[0];
        if (yamlFiles.Length == 0)
        {
            Skip("Serial share BL4 donor corpus append",
                "donated saves are local-only and absent here");
            return;
        }

        int appended = 0;
        bool appendClean = true;
        foreach (var file in yamlFiles)
        {
            var yaml = File.ReadAllText(file);
            var kind = Oak2SaveFile.DetectKind(yaml);
            if (kind == Oak2SaveKind.Unknown)
            {
                continue;
            }

            string container = kind == Oak2SaveKind.Character
                ? "backpack" : "bank";
            var before = Oak2Yaml.EnumerateSerials(yaml);
            var after = Oak2Yaml.AddSerialSlot(yaml, container, SyntheticSerial);
            if (after == null)
            {
                appendClean = false;
                continue;
            }

            var afterSlots = Oak2Yaml.EnumerateSerials(after);
            var created = Oak2SaveFile.CreateFromYaml(after, FakeSteamId);
            var reopened = Oak2SaveFile.Deserialize(
                created.Serialize(), FakeSteamId);
            if (afterSlots.Count != before.Count + 1 ||
                afterSlots.Count(s => s.Serial == SyntheticSerial) <
                    before.Count(s => s.Serial == SyntheticSerial) + 1 ||
                reopened.YamlText != after)
            {
                appendClean = false;
            }

            appended++;
        }

        Check(appended > 0 && appendClean,
            "Serial share: BL4 paste appends cleanly to all " + appended +
            " donated backpacks and banks");
    }
}
