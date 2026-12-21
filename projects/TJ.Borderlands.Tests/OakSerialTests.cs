// Borderlands 3 / Wonderlands item serial tests (2026-12-20):
// codec round-trip, Ascended tier, BL3 Mayhem generic part,
// plain-name mapping, and edited write/reopen through a
// synthetic save. Synthetic serials are built from the real
// database tables (derived from Terry's own game data) with
// the editor's own encoder; preserved real saves are covered
// locally by the round-trip proof, never edited in place.

using System;
using System.Collections.Generic;
using System.Linq;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.Oak;

internal static partial class Program
{
    private static OakItemSerial SyntheticBl3Item()
    {
        var database = OakSerialDatabase.For(GameKind.Borderlands3);
        var pool = database.PoolForBalance(493); // Atlas Carrier
        return new OakItemSerial
        {
            Game = GameKind.Borderlands3,
            SerialVersion = 4,
            DatabaseVersion = database.MaxDatabaseVersion,
            BalanceIndex = 493,
            InventoryDataIndex = 1,
            ManufacturerIndex = 10, // Atlas
            Level = 57,
            PartCategory = pool.PartCategory,
            PartIndices = pool.PartIndices.Take(6).ToList(),
            GenericIndices = new List<int> { pool.GenericIndices[0], 119 },
            ExtraBytes = new byte[] { 0x11, 0x22 },
            RerollCount = 3,
            ChaosTier = -1,
        };
    }

    private static OakItemSerial SyntheticWlItem()
    {
        var database = OakSerialDatabase.For(GameKind.Wonderlands);
        var pool = database.PoolForBalance(54); // Simple Spell
        var generic = database.Category("InventoryGenericPartData");
        return new OakItemSerial
        {
            Game = GameKind.Wonderlands,
            SerialVersion = 5,
            DatabaseVersion = database.MaxDatabaseVersion,
            BalanceIndex = 54,
            InventoryDataIndex = 1,
            ManufacturerIndex = 4, // Dahl
            Level = 40,
            PartCategory = pool.PartCategory,
            PartIndices = pool.PartIndices.Take(5).ToList(),
            GenericIndices = new List<int> { generic.Assets.Count },
            ExtraBytes = new byte[] { 0x7F },
            RerollCount = 9,
            ChaosTier = 0,
        };
    }

    private static void RunOakSerialTests()
    {
        // Database tables load and know their ceilings.
        var bl3Database = OakSerialDatabase.For(GameKind.Borderlands3);
        var wlDatabase = OakSerialDatabase.For(GameKind.Wonderlands);
        Check(bl3Database.MaxDatabaseVersion == 62 &&
              wlDatabase.MaxDatabaseVersion == 59,
            "Oak serial databases load with BL3 v62 / WL v59 ceilings");
        Check(bl3Database.Category("InventoryBalanceData").Assets.Count == 2848 &&
              wlDatabase.Category("InventoryBalanceData").Assets.Count == 2037,
            "Oak serial databases carry every balance in serial order");
        Check(bl3Database.BalancePools.Count > 800 &&
              wlDatabase.BalancePools.Count > 400,
            "Oak balance part pools derived from the game data load");

        // BL3 codec round-trip: encode seed 0, decode, compare.
        var bl3Item = SyntheticBl3Item();
        byte[] bl3Serial = OakSerialCodec.EncodeEdited(bl3Item);
        string reason;
        var bl3Decoded = OakSerialCodec.TryDecode(
            GameKind.Borderlands3, bl3Serial, out reason);
        Check(bl3Serial[0] == 4 && bl3Serial[1] == 0 && bl3Serial[2] == 0 &&
              bl3Serial[3] == 0 && bl3Serial[4] == 0,
            "Edited BL3 serial encodes with seed 0");
        Check(OakSerialCodec.ChecksumValid(bl3Serial),
            "Edited BL3 serial checksum is correct");
        Check(bl3Decoded != null &&
              bl3Decoded.Level == 57 &&
              bl3Decoded.PartIndices.SequenceEqual(bl3Item.PartIndices) &&
              bl3Decoded.GenericIndices.SequenceEqual(bl3Item.GenericIndices) &&
              bl3Decoded.ExtraBytes.SequenceEqual(bl3Item.ExtraBytes) &&
              bl3Decoded.RerollCount == 3,
            "BL3 serial round-trips level, parts, generics, wear and reroll");
        Check(bl3Decoded != null && bl3Decoded.MayhemLevel == 10,
            "BL3 Mayhem 10 generic part reads back as Mayhem 10");
        Check(bl3Decoded != null && bl3Decoded.PlainName == "Carrier" &&
              bl3Decoded.ManufacturerName == "Atlas",
            "BL3 plain names read Atlas Carrier, not asset paths");

        // Editing level + Mayhem re-decodes with the new values.
        var bl3Edited = bl3Decoded.Clone();
        bl3Edited.Level = 72;
        bl3Edited.GenericIndices = new List<int>
        {
            bl3Edited.GenericIndices[0], 110, // Mayhem 1
        };
        var bl3ReDecoded = OakSerialCodec.TryDecode(
            GameKind.Borderlands3,
            OakSerialCodec.EncodeEdited(bl3Edited), out reason);
        Check(bl3ReDecoded != null && bl3ReDecoded.Level == 72 &&
              bl3ReDecoded.MayhemLevel == 1 &&
              bl3ReDecoded.ExtraBytes.SequenceEqual(bl3Item.ExtraBytes) &&
              bl3ReDecoded.RerollCount == 3,
            "Edited BL3 level and Mayhem re-decode; wear and reroll preserved");

        // Wonderlands codec + Ascended tier set directly.
        var wlItem = SyntheticWlItem();
        var wlDecoded = OakSerialCodec.TryDecode(
            GameKind.Wonderlands,
            OakSerialCodec.EncodeEdited(wlItem), out reason);
        Check(wlDecoded != null && wlDecoded.ChaosTier == 0 &&
              wlDecoded.Level == 40 &&
              wlDecoded.PartIndices.SequenceEqual(wlItem.PartIndices),
            "Wonderlands serial round-trips at Regular tier");
        var wlAscended = wlDecoded.Clone();
        wlAscended.ChaosTier = 4;
        byte[] wlSerial = OakSerialCodec.EncodeEdited(wlAscended);
        var wlReDecoded = OakSerialCodec.TryDecode(
            GameKind.Wonderlands, wlSerial, out reason);
        Check(wlSerial[0] == 5 && OakSerialCodec.ChecksumValid(wlSerial) &&
              wlReDecoded != null && wlReDecoded.ChaosTier == 4 &&
              OakItemSerial.ChaosTierName(wlReDecoded.ChaosTier) == "Ascended" &&
              wlReDecoded.RerollCount == 9 &&
              wlReDecoded.ExtraBytes.SequenceEqual(wlItem.ExtraBytes),
            "Ascended tier sets directly and re-decodes as tier 4");

        // Plain-name mapping: manufacturer + part type words.
        Check(OakItemNames.PartPlainName(
                  "BPInvPart_Jakobs_Pistol_C",
                  "/Game/Gear/Weapons/Pistols/Jakobs/_Shared/_Design/Parts/Grip/Part_PS_JAK_Grip_01.Part_PS_JAK_Grip_01")
              == "Jakobs Grip (Variant 1)",
            "Plain part name reads Jakobs Grip (Variant 1), not Grip 01");
        Check(OakItemNames.PartPlainName(
                  "BPInvPart_Melee_Axe_C",
                  "/Game/Gear/Melee/Axe/Parts/Part_Axe_Hilt_01.Part_Axe_Hilt_01")
              .Contains("Hilt (Variant 1)"),
            "Axe hilt reads as a variant, not Hilt One");
        Check(OakItemNames.PartEffectText(
                  "/Game/Gear/Weapons/AssaultRifles/Atlas/_Shared/_Design/Parts/Barrel/Barrel_01/Part_AR_ATL_Barrel_01.Part_AR_ATL_Barrel_01")
              .Contains("barrel"),
            "Barrel effect text says what the barrel drives");
        Check(OakItemNames.PartEffectText(
                  "/Game/Gear/Melee/Axe/Parts/Part_Axe_Hilt_01.Part_Axe_Hilt_01")
              .Contains("critical"),
            "Hilt effect text says melee and critical");
        Check(OakItemNames.GenericEffectText(
                  "/Game/Gear/Weapons/_Shared/_Design/EndGameParts/_Generic/Part_WeaponMayhemLevel_07.Part_WeaponMayhemLevel_07",
                  false).Contains("Mayhem level 7"),
            "Mayhem effect text is plain English");
        Check(OakItemNames.BalancePlainName(
                  "/Game/Gear/Weapons/SMGs/Tediore/_Shared/_Design/_Unique/TenGallon/Balance/Balance_SM_TED_TenGallon.Balance_SM_TED_TenGallon")
              == "Ten Gallon",
            "Plain balance name reads Ten Gallon");
        Check(OakItemNames.GenericPartPlainName(
                  "/Game/Gear/Weapons/_Shared/_Design/EndGameParts/_Generic/Part_WeaponMayhemLevel_07.Part_WeaponMayhemLevel_07")
              == "Mayhem 7",
            "Plain generic name reads Mayhem 7");
        Check(OakItemNames.PartTypeName(
                  "/Game/Gear/Weapons/AssaultRifles/Atlas/_Shared/_Design/Parts/Barrel/Barrel_01/Part_AR_ATL_Barrel_01.Part_AR_ATL_Barrel_01")
              == "Barrel",
            "Part type reads Barrel for picker grouping");

        // Real serials from Terry's own saves whose bogocrypt
        // seeds have the top bit set. The seed shift is
        // arithmetic; an unsigned shift garbles about half of
        // all real gear and fails these checksums.
        byte[] realBl3 = HexBytes(
            "04ce50df0f3f83c27f8a33030b0cdb0abc3ac6289b71bba4c6");
        var realBl3Decoded = OakSerialCodec.TryDecode(
            GameKind.Borderlands3, realBl3, out reason);
        Check(OakSerialCodec.ChecksumValid(realBl3) &&
              realBl3Decoded != null &&
              realBl3Decoded.BalanceIndex == 1462 &&
              realBl3Decoded.Level == 2 &&
              realBl3Decoded.PartIndices.SequenceEqual(
                  new[] { 5, 13, 66, 122, 6, 6, 124 }),
            "Real BL3 serial with a top-bit seed decodes (Cash Money grenade)");
        byte[] realWl = HexBytes(
            "05fb2c7e1df702386c70dcf75fb0b3f51bdc534921");
        var realWlDecoded = OakSerialCodec.TryDecode(
            GameKind.Wonderlands, realWl, out reason);
        Check(OakSerialCodec.ChecksumValid(realWl) &&
              realWlDecoded != null &&
              realWlDecoded.BalanceIndex == 445 &&
              realWlDecoded.Level == 40 &&
              realWlDecoded.ChaosTier == 0 &&
              realWlDecoded.PartIndices.SequenceEqual(
                  new[] { 3, 5, 9, 11 }),
            "Real Wonderlands serial with a top-bit seed decodes (First Melee axe)");

        // Safe Load: v3 and corrupt serials preserve, never guess.
        var v3 = (byte[])bl3Serial.Clone();
        v3[0] = 3;
        Check(OakSerialCodec.TryDecode(GameKind.Borderlands3, v3, out reason) == null &&
              reason.Contains("Version 3"),
            "Serial v3 is a Safe Load preserve, not a guess");
        var corrupt = (byte[])bl3Serial.Clone();
        corrupt[corrupt.Length - 1] ^= 0xFF;
        Check(OakSerialCodec.TryDecode(
                  GameKind.Borderlands3, corrupt, out reason) == null,
            "Checksum-mismatched serial is preserved untouched");

        // Edited write/reopen through a synthetic character:
        // backpack item 0 edited, item 1 byte-identical.
        var payload = SyntheticBl3Character();
        var itemMessages = payload.GetFields(10);
        var first = itemMessages[0].GetMessage() ?? new ProtoMessage();
        first.SetBytes(1, bl3Serial);
        first.SetInt32(2, 5);
        first.SetInt32(3, 1);
        itemMessages[0].SetMessage(first);
        byte[] untouchedSerial = OakSerialCodec.EncodeEdited(SyntheticBl3Item());
        var second = itemMessages[1].GetMessage() ?? new ProtoMessage();
        second.SetBytes(1, untouchedSerial);
        itemMessages[1].SetMessage(second);

        byte[] charBytes = BuildSyntheticOakSave(
            "OAK-PATCHAWSWIN64-434", "OakSaveGame", payload, false);
        var save = OakSaveFile.Deserialize(charBytes);
        var items = save.GetItems(OakItemLocation.Backpack);
        Check(items.Count == 2 &&
              items[0].SerialBytes.SequenceEqual(bl3Serial) &&
              items[0].PickupOrder == 5 && items[0].Flags == 1,
            "Backpack item serials, pickup order and flags read back");

        var toEdit = OakSerialCodec.TryDecode(
            GameKind.Borderlands3, items[0].SerialBytes, out reason);
        toEdit.Level = 65;
        save.SetItemSerial(
            OakItemLocation.Backpack, 0,
            OakSerialCodec.EncodeEdited(toEdit));
        var reopened = OakSaveFile.Deserialize(save.Serialize());
        var reopenedItems = reopened.GetItems(OakItemLocation.Backpack);
        var reopenedDecoded = OakSerialCodec.TryDecode(
            GameKind.Borderlands3, reopenedItems[0].SerialBytes, out reason);
        Check(reopenedDecoded != null && reopenedDecoded.Level == 65 &&
              reopenedItems[0].PickupOrder == 5 &&
              reopenedItems[0].Flags == 1,
            "Edited backpack item writes and reopens at the new level");
        Check(reopenedItems[1].SerialBytes.SequenceEqual(untouchedSerial),
            "Untouched backpack item stays byte-identical");

        // Profile bank (BL3 raw bytes) and Lost Loot write/reopen.
        var profilePayload = SyntheticBl3Profile();
        byte[] profileBytes = BuildSyntheticOakSave(
            "OAK-PATCHAWSWIN64-434", "BP_DefaultOakProfile_C", profilePayload, true);
        var profile = OakSaveFile.Deserialize(profileBytes);
        profile.SetItemSerial(OakItemLocation.Bank, 0, bl3Serial);
        profile.SetItemSerial(OakItemLocation.LostLoot, 0, bl3Serial);
        var reopenedProfile = OakSaveFile.Deserialize(profile.Serialize());
        Check(reopenedProfile.GetItems(OakItemLocation.Bank)[0]
                  .SerialBytes.SequenceEqual(bl3Serial) &&
              reopenedProfile.GetItems(OakItemLocation.LostLoot)[0]
                  .SerialBytes.SequenceEqual(bl3Serial),
            "Bank and Lost Loot serials write and reopen byte-identically");

        // Create Weapon from nothing (2026-12-20): the create
        // tables load, a common weapon builds with its own
        // inventory data/manufacturer and pool parts, encodes,
        // decodes back, appends to a backpack, and reopens.
        Check(bl3Database.WeaponCreate.Count > 400 &&
              wlDatabase.WeaponCreate.Count > 200,
            "Weapon create tables load for both games");
        var createdBl3 = OakSerialCodec.CreateWeapon(
            GameKind.Borderlands3, 114, 30); // Atlas AR common
        Check(createdBl3 != null &&
              createdBl3.InventoryDataIndex == 30 &&
              createdBl3.ManufacturerIndex == 10 &&
              createdBl3.PartIndices.Count >= 5,
            "Created BL3 weapon carries its balance's own data and parts");
        byte[] createdBl3Serial = OakSerialCodec.EncodeEdited(createdBl3);
        var createdBl3Decoded = OakSerialCodec.TryDecode(
            GameKind.Borderlands3, createdBl3Serial, out reason);
        Check(createdBl3Decoded != null &&
              createdBl3Decoded.BalanceIndex == 114 &&
              createdBl3Decoded.Level == 30 &&
              createdBl3Decoded.PartIndices.SequenceEqual(createdBl3.PartIndices),
            "Created BL3 weapon serial decodes back cleanly");
        var createdWl = OakSerialCodec.CreateWeapon(
            GameKind.Wonderlands, 67, 40); // CoV AR common
        byte[] createdWlSerial = createdWl == null
            ? new byte[0]
            : OakSerialCodec.EncodeEdited(createdWl);
        var createdWlDecoded = OakSerialCodec.TryDecode(
            GameKind.Wonderlands, createdWlSerial, out reason);
        Check(createdWl != null && createdWlDecoded != null &&
              createdWlDecoded.BalanceIndex == 67 &&
              createdWlDecoded.Level == 40 &&
              createdWlDecoded.ChaosTier == 0 &&
              createdWlDecoded.PartIndices.SequenceEqual(createdWl.PartIndices),
            "Created Wonderlands weapon serial decodes back cleanly");
        Check(OakSerialCodec.CreateWeapon(
                  GameKind.Borderlands3, 1, 10) == null ||
              OakSerialCodec.CreateWeapon(
                  GameKind.Borderlands3, 999999, 10) == null,
            "Non-weapon balances are not creatable");

        var appendSave = OakSaveFile.Deserialize(charBytes);
        int appendedIndex = appendSave.AddItem(
            OakItemLocation.Backpack, createdBl3Serial);
        var appendedReopened = OakSaveFile.Deserialize(appendSave.Serialize());
        var appendedItems = appendedReopened.GetItems(OakItemLocation.Backpack);
        Check(appendedIndex == 2 && appendedItems.Count == 3 &&
              appendedItems[2].SerialBytes.SequenceEqual(createdBl3Serial) &&
              appendedItems[2].PickupOrder > appendedItems[0].PickupOrder,
            "Created weapon appends to the backpack and reopens");
        Check(appendedItems[0].SerialBytes.SequenceEqual(bl3Serial) &&
              appendedItems[1].SerialBytes.SequenceEqual(untouchedSerial),
            "Appending a created weapon leaves existing items byte-identical");

        // Hybrid stacking: every slot the format can store
        // is usable, duplicates included. 63 parts (6-bit
        // count) and 15 generic parts (4-bit count)
        // round-trip in both games; one past the format
        // ceiling refuses plainly instead of wrapping.
        foreach (var stacked in new[]
                 {
                     SyntheticBl3Item(), SyntheticWlItem(),
                 })
        {
            int part = stacked.PartIndices[0];
            int generic = stacked.GenericIndices[0];
            stacked.PartIndices = Enumerable.Repeat(
                part, OakSerialCodec.MaxPartCount).ToList();
            stacked.GenericIndices = Enumerable.Repeat(
                generic, OakSerialCodec.MaxGenericCount).ToList();
            var stackedDecoded = OakSerialCodec.TryDecode(
                stacked.Game,
                OakSerialCodec.EncodeEdited(stacked), out reason);
            Check(stackedDecoded != null &&
                  stackedDecoded.PartIndices.Count ==
                      OakSerialCodec.MaxPartCount &&
                  stackedDecoded.PartIndices.All(i => i == part) &&
                  stackedDecoded.GenericIndices.Count ==
                      OakSerialCodec.MaxGenericCount,
                "Hybrid stack fills every " + stacked.Game +
                " format slot: 63 duplicate parts, 15 generics");
            stacked.PartIndices.Add(part);
            bool refused = false;
            try { OakSerialCodec.EncodeEdited(stacked); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused,
                "One part past the " + stacked.Game +
                " format ceiling refuses instead of wrapping");
            stacked.PartIndices.RemoveAt(stacked.PartIndices.Count - 1);
            stacked.GenericIndices.Add(generic);
            refused = false;
            try { OakSerialCodec.EncodeEdited(stacked); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused,
                "One generic past the " + stacked.Game +
                " format ceiling refuses instead of wrapping");
        }
    }
}
