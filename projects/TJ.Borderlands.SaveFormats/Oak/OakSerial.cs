// Borderlands 3 / Wonderlands item serial codec (2026-12-20).
//
// A serial is: 1 version byte (BL3 = 4, Wonderlands = 5,
// old BL3 = 3), a 4-byte big-endian bogocrypt seed, then the
// rest bogocrypt-obfuscated unless the seed is 0. Decrypted,
// it starts with a 2-byte checksum, then an LSB-first
// bitstream: 8 bits that are always 128, 7 bits of serial
// database version, then 1-based indices into the game's
// InventorySerialNumberDatabase categories (balance,
// inventory data, manufacturer), a 7-bit level, a 6-bit part
// count and that many part indices from the balance's part
// category, a 4-bit generic-part count and that many generic
// indices (anointments/enchantments, and BL3's Mayhem level),
// an 8-bit extra-byte count plus those bytes (wear), 4 bits
// that must be 0, an 8-bit reroll count (serial v4/v5), and
// for Wonderlands a trailing 7-bit Chaos tier (0-4, where
// 4 is Ascended). Index bit widths depend on the database
// version; the tables live in OakSerialDatabase and were
// derived from Terry's own installed game data.
//
// Edited items are written back with seed 0 (no obfuscation),
// the same serial/database version they came in with, a fresh
// checksum, and every field the user did not touch preserved.
// Untouched items are never re-encoded at all, so their bytes
// stay exactly as the game wrote them. Serial v3 (the old
// pre-2020 BL3 format) and anything that does not decode
// cleanly are preserved byte-for-byte and shown as Safe Load
// rows instead of being guessed at.

using System;
using System.Collections.Generic;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.GameInfo.Oak;

namespace TJ.Borderlands.SaveFormats.Oak
{
    public sealed class OakItemSerial
    {
        public GameKind Game { get; set; }
        public byte SerialVersion { get; set; }
        public uint Seed { get; set; }
        public int DatabaseVersion { get; set; }
        public int BalanceIndex { get; set; }
        public int InventoryDataIndex { get; set; }
        public int ManufacturerIndex { get; set; }
        public int Level { get; set; }
        public string PartCategory { get; set; }
        public List<int> PartIndices { get; set; }
        public List<int> GenericIndices { get; set; }
        public byte[] ExtraBytes { get; set; }
        public int RerollCount { get; set; }
        // Wonderlands only; -1 for Borderlands 3.
        public int ChaosTier { get; set; }
        public byte[] OriginalBytes { get; set; }

        public OakItemSerial Clone()
        {
            return new OakItemSerial
            {
                Game = this.Game,
                SerialVersion = this.SerialVersion,
                Seed = this.Seed,
                DatabaseVersion = this.DatabaseVersion,
                BalanceIndex = this.BalanceIndex,
                InventoryDataIndex = this.InventoryDataIndex,
                ManufacturerIndex = this.ManufacturerIndex,
                Level = this.Level,
                PartCategory = this.PartCategory,
                PartIndices = new List<int>(this.PartIndices ?? new List<int>()),
                GenericIndices = new List<int>(this.GenericIndices ?? new List<int>()),
                ExtraBytes = this.ExtraBytes == null
                    ? new byte[0]
                    : (byte[])this.ExtraBytes.Clone(),
                RerollCount = this.RerollCount,
                ChaosTier = this.ChaosTier,
                OriginalBytes = this.OriginalBytes == null
                    ? null
                    : (byte[])this.OriginalBytes.Clone(),
            };
        }

        public string BalancePath
        {
            get
            {
                return OakSerialDatabase.For(this.Game)
                    .AssetPath("InventoryBalanceData", this.BalanceIndex);
            }
        }

        public string ManufacturerPath
        {
            get
            {
                return OakSerialDatabase.For(this.Game)
                    .AssetPath("ManufacturerData", this.ManufacturerIndex);
            }
        }

        public string PlainName
        {
            get { return OakItemNames.BalancePlainName(this.BalancePath); }
        }

        public string ManufacturerName
        {
            get { return OakItemNames.ManufacturerPlainName(this.ManufacturerPath); }
        }

        // BL3 item Mayhem is a generic part, levels 1-10;
        // 0 means no Mayhem part on the item.
        public int MayhemLevel
        {
            get
            {
                var database = OakSerialDatabase.For(this.Game);
                foreach (int index in this.GenericIndices ?? new List<int>())
                {
                    string path = database.AssetPath("InventoryGenericPartData", index);
                    int level = OakItemNames.MayhemLevelOfGenericPart(path);
                    if (level > 0)
                    {
                        return level;
                    }
                }

                return 0;
            }
        }

        public static string ChaosTierName(int tier)
        {
            switch (tier)
            {
                case 0: return "Regular";
                case 1: return "Chaotic";
                case 2: return "Volatile";
                case 3: return "Primordial";
                case 4: return "Ascended";
                default: return "Chaos Tier " + tier;
            }
        }
    }

    public static class OakSerialCodec
    {
        // The serial format itself stores the part count in
        // 6 bits and the generic-part count in 4 bits, so
        // 63 parts and 15 generic parts are the format's own
        // ceiling. The editor sets no lower limit of its
        // own: hybrid stacking may use every slot the
        // format can store, duplicates included, and the
        // game decides what it accepts in game.
        public const int MaxPartCount = 63;
        public const int MaxGenericCount = 15;

        // Decode a serial. Returns null and sets reason when
        // the serial must be preserved untouched instead
        // (old format, newer database than the tables know,
        // checksum mismatch, unknown balance/category, or a
        // bitstream that does not end cleanly).
        public static OakItemSerial TryDecode(
            GameKind game, byte[] serial, out string reason)
        {
            reason = null;
            if (serial == null || serial.Length < 8)
            {
                reason = "Serial Is Too Short To Decode";
                return null;
            }

            byte version = serial[0];
            if (version == 3)
            {
                reason = "Old Serial Format (Version 3) — Preserved Untouched";
                return null;
            }

            if (version != 4 && version != 5)
            {
                reason = "Unknown Serial Version " + version + " — Preserved Untouched";
                return null;
            }

            uint seed = (uint)((serial[1] << 24) | (serial[2] << 16) |
                               (serial[3] << 8) | serial[4]);
            byte[] plain = seed == 0
                ? Slice(serial, 5, serial.Length - 5)
                : BogocryptDecrypt(seed, Slice(serial, 5, serial.Length - 5));
            if (plain.Length < 4)
            {
                reason = "Serial Is Too Short To Decode";
                return null;
            }

            int storedChecksum = (plain[0] << 8) | plain[1];
            if (storedChecksum != ComputeChecksum(serial, plain))
            {
                reason = "Checksum Does Not Match — Preserved Untouched";
                return null;
            }

            var database = OakSerialDatabase.For(game);
            var head = new BitReader(plain, 2);
            OakItemSerial item;
            try
            {
                int marker = head.Read(8);
                if (marker != 128)
                {
                    reason = "Serial Marker Is Not 128 — Preserved Untouched";
                    return null;
                }

                int databaseVersion = head.Read(7);
                if (databaseVersion > database.MaxDatabaseVersion)
                {
                    reason = "Serial Database Version " + databaseVersion +
                             " Is Newer Than This Editor Knows (" +
                             database.MaxDatabaseVersion + ") — Preserved Untouched";
                    return null;
                }

                item = new OakItemSerial
                {
                    Game = game,
                    SerialVersion = version,
                    Seed = seed,
                    DatabaseVersion = databaseVersion,
                    BalanceIndex = head.Read(Bits(database, "InventoryBalanceData", databaseVersion)),
                    InventoryDataIndex = head.Read(Bits(database, "InventoryData", databaseVersion)),
                    ManufacturerIndex = head.Read(Bits(database, "ManufacturerData", databaseVersion)),
                    Level = head.Read(7),
                    ChaosTier = version >= 5 ? 0 : -1,
                    OriginalBytes = (byte[])serial.Clone(),
                };
            }
            catch (Exception)
            {
                reason = "Serial Ends Before Its Header Does — Preserved Untouched";
                return null;
            }

            if (database.AssetPath("InventoryBalanceData", item.BalanceIndex) == null)
            {
                reason = "Balance Index " + item.BalanceIndex +
                         " Is Not In The Serial Database — Preserved Untouched";
                return null;
            }

            int partCountPosition = head.Position;
            int partCount;
            try
            {
                partCount = head.Read(6);
            }
            catch (Exception)
            {
                reason = "Serial Ends Before Its Part Count — Preserved Untouched";
                return null;
            }

            // The part category comes from the balance's pool.
            // Items with no parts (eridium stacks, charges)
            // need no category at all. When the pool is unknown
            // but exactly one category parses the whole serial
            // cleanly, that category is unambiguous and is used;
            // anything else is preserved, never guessed.
            var pool = database.PoolForBalance(item.BalanceIndex);
            var candidates = new List<string>();
            if (pool != null && pool.PartCategory != null)
            {
                candidates.Add(pool.PartCategory);
            }
            else if (partCount == 0)
            {
                candidates.Add(string.Empty);
            }
            else
            {
                foreach (var category in database.Categories.Values)
                {
                    if (category.Name.StartsWith("BPInvPart", StringComparison.Ordinal) == true &&
                        category.Name.StartsWith("BPInvPartSet", StringComparison.Ordinal) == false &&
                        category.BitsForVersion(item.DatabaseVersion) > 0)
                    {
                        candidates.Add(category.Name);
                    }
                }
            }

            OakItemSerial decoded = null;
            int cleanParses = 0;
            foreach (string candidate in candidates)
            {
                var attempt = item.Clone();
                attempt.PartCategory = candidate;
                var reader = new BitReader(plain, 2) { Position = partCountPosition };
                string error;
                if (TryReadBody(database, attempt, reader, out error) == true)
                {
                    cleanParses++;
                    decoded = attempt;
                    if (candidates.Count == 1)
                    {
                        break;
                    }
                }
            }

            if (decoded == null || cleanParses != 1)
            {
                reason = decoded == null
                    ? "Part Data Does Not Decode Cleanly — Preserved Untouched"
                    : "Part Category Is Ambiguous For This Balance — Preserved Untouched";
                return null;
            }

            return decoded;
        }

        private static bool TryReadBody(
            OakSerialDatabase database, OakItemSerial item,
            BitReader reader, out string error)
        {
            error = null;
            try
            {
                int partCount = reader.Read(6);
                item.PartIndices = new List<int>();
                if (partCount > 0)
                {
                    int partBits = Bits(database, item.PartCategory, item.DatabaseVersion);
                    var category = database.Category(item.PartCategory);
                    for (int i = 0; i < partCount; i++)
                    {
                        int index = reader.Read(partBits);
                        if (category == null || category.AssetPath(index) == null)
                        {
                            error = "part index out of range";
                            return false;
                        }

                        item.PartIndices.Add(index);
                    }
                }

                int genericCount = reader.Read(4);
                item.GenericIndices = new List<int>();
                if (genericCount > 0)
                {
                    int genericBits = Bits(
                        database, "InventoryGenericPartData", item.DatabaseVersion);
                    var generic = database.Category("InventoryGenericPartData");
                    for (int i = 0; i < genericCount; i++)
                    {
                        int index = reader.Read(genericBits);
                        if (generic == null || generic.AssetPath(index) == null)
                        {
                            error = "generic index out of range";
                            return false;
                        }

                        item.GenericIndices.Add(index);
                    }
                }

                int extraCount = reader.Read(8);
                item.ExtraBytes = new byte[extraCount];
                for (int i = 0; i < extraCount; i++)
                {
                    item.ExtraBytes[i] = (byte)reader.Read(8);
                }

                if (reader.Read(4) != 0)
                {
                    error = "must-be-zero bits are set";
                    return false;
                }

                item.RerollCount = reader.Read(8);
                if (item.SerialVersion >= 5)
                {
                    item.ChaosTier = reader.Read(7);
                    if (item.ChaosTier > 4)
                    {
                        error = "chaos tier out of range";
                        return false;
                    }
                }

                // Only zero padding may remain, and less than a
                // whole byte of it.
                if (reader.Remaining >= 8)
                {
                    error = "trailing data after the serial";
                    return false;
                }

                while (reader.Remaining > 0)
                {
                    if (reader.Read(1) != 0)
                    {
                        error = "trailing padding is not zero";
                        return false;
                    }
                }

                return true;
            }
            catch (Exception)
            {
                error = "bitstream ended early";
                return false;
            }
        }

        // Create a brand-new weapon serial from nothing
        // (2026-12-20): the balance's own inventory data and
        // manufacturer, one part per part type from the
        // balance's own pool with common parts first, no
        // anointment/enchantment, no wear. Returns null when
        // the balance is not a creatable weapon.
        public static OakItemSerial CreateWeapon(
            GameKind game, int balanceIndex, int level)
        {
            var database = OakSerialDatabase.For(game);
            var info = database.CreateInfoForBalance(balanceIndex);
            var pool = database.PoolForBalance(balanceIndex);
            if (info == null || pool == null || pool.PartIndices.Count == 0)
            {
                return null;
            }

            var ranked = new List<KeyValuePair<int, int>>();
            foreach (int partIndex in pool.PartIndices)
            {
                string path = database.AssetPath(
                    pool.PartCategory, partIndex) ?? string.Empty;
                int rank = 2;
                if (path.IndexOf("Common", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("_01", StringComparison.Ordinal) >= 0)
                {
                    rank = 0;
                }
                else if (path.IndexOf("_Unique", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         path.IndexOf("Legendary", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    rank = 3;
                }

                ranked.Add(new KeyValuePair<int, int>(rank, partIndex));
            }

            ranked.Sort((left, right) =>
                left.Key != right.Key
                    ? left.Key.CompareTo(right.Key)
                    : left.Value.CompareTo(right.Value));
            var parts = new List<int>();
            var seenTypes = new HashSet<string>();
            foreach (var pair in ranked)
            {
                string path = database.AssetPath(pool.PartCategory, pair.Value);
                string type = OakItemNames.PartTypeName(path);
                if (type.Length == 0)
                {
                    type = path ?? pair.Value.ToString();
                }

                if (seenTypes.Add(type) == true)
                {
                    parts.Add(pair.Value);
                }
            }

            bool wonderlands = game == GameKind.Wonderlands;
            return new OakItemSerial
            {
                Game = game,
                SerialVersion = (byte)(wonderlands == true ? 5 : 4),
                DatabaseVersion = database.MaxDatabaseVersion,
                BalanceIndex = balanceIndex,
                InventoryDataIndex = info.InventoryDataIndex,
                ManufacturerIndex = info.ManufacturerIndex,
                Level = Math.Max(0, Math.Min(127, level)),
                PartCategory = pool.PartCategory,
                PartIndices = parts,
                GenericIndices = new List<int>(),
                ExtraBytes = new byte[0],
                RerollCount = 0,
                ChaosTier = wonderlands == true ? 0 : -1,
            };
        }

        // Encode an edited item with seed 0. The serial and
        // database versions, wear bytes, reroll count, and
        // Chaos tier carry over unless the caller changed them
        // on the model first.
        public static byte[] EncodeEdited(OakItemSerial item)
        {
            var database = OakSerialDatabase.For(item.Game);
            var writer = new BitWriter();
            writer.Write(128, 8);
            writer.Write(item.DatabaseVersion, 7);
            writer.Write(item.BalanceIndex,
                Bits(database, "InventoryBalanceData", item.DatabaseVersion));
            writer.Write(item.InventoryDataIndex,
                Bits(database, "InventoryData", item.DatabaseVersion));
            writer.Write(item.ManufacturerIndex,
                Bits(database, "ManufacturerData", item.DatabaseVersion));
            writer.Write(item.Level & 0x7F, 7);

            var parts = item.PartIndices ?? new List<int>();
            if (parts.Count > MaxPartCount)
            {
                throw new InvalidOperationException(
                    "This item carries " + parts.Count + " parts, but the " +
                    "Borderlands 3 / Wonderlands serial stores the part " +
                    "count in 6 bits, so " + MaxPartCount + " is the most " +
                    "the format itself can hold. Remove " +
                    (parts.Count - MaxPartCount) + " part(s) and save again; " +
                    "nothing was written.");
            }

            writer.Write(parts.Count, 6);
            if (parts.Count > 0)
            {
                int partBits = Bits(database, item.PartCategory, item.DatabaseVersion);
                foreach (int index in parts)
                {
                    writer.Write(index, partBits);
                }
            }

            var generics = item.GenericIndices ?? new List<int>();
            if (generics.Count > MaxGenericCount)
            {
                throw new InvalidOperationException(
                    "This item carries " + generics.Count + " anointment / " +
                    "enchantment parts, but the serial stores that count " +
                    "in 4 bits, so " + MaxGenericCount + " is the most the " +
                    "format itself can hold. Remove " +
                    (generics.Count - MaxGenericCount) +
                    " and save again; nothing was written.");
            }

            writer.Write(generics.Count, 4);
            if (generics.Count > 0)
            {
                int genericBits = Bits(
                    database, "InventoryGenericPartData", item.DatabaseVersion);
                foreach (int index in generics)
                {
                    writer.Write(index, genericBits);
                }
            }

            var extra = item.ExtraBytes ?? new byte[0];
            writer.Write(extra.Length & 0xFF, 8);
            foreach (byte value in extra)
            {
                writer.Write(value, 8);
            }

            writer.Write(0, 4);
            writer.Write(item.RerollCount & 0xFF, 8);
            if (item.SerialVersion >= 5)
            {
                int tier = item.ChaosTier < 0 ? 0 : item.ChaosTier;
                writer.Write(tier & 0x7F, 7);
            }

            byte[] body = writer.ToArray();
            var serial = new byte[5 + 2 + body.Length];
            serial[0] = item.SerialVersion;
            // Seed 0: bytes 1-4 stay zero, body is plain.
            Array.Copy(body, 0, serial, 7, body.Length);
            var plain = Slice(serial, 5, serial.Length - 5);
            int checksum = ComputeChecksum(serial, plain);
            serial[5] = (byte)(checksum >> 8);
            serial[6] = (byte)(checksum & 0xFF);
            return serial;
        }

        // Checksum over the 5 header bytes, two 0xFF bytes in
        // place of the checksum itself, and the decrypted
        // bytes after the checksum, folded to 16 bits.
        public static int ComputeChecksum(byte[] serial, byte[] plain)
        {
            var data = new byte[5 + 2 + Math.Max(0, plain.Length - 2)];
            Array.Copy(serial, 0, data, 0, 5);
            data[5] = 0xFF;
            data[6] = 0xFF;
            if (plain.Length > 2)
            {
                Array.Copy(plain, 2, data, 7, plain.Length - 2);
            }

            uint crc = Crc32.Hash(data);
            return (int)((crc >> 16) ^ (crc & 0xFFFF));
        }

        public static bool ChecksumValid(byte[] serial)
        {
            if (serial == null || serial.Length < 7)
            {
                return false;
            }

            uint seed = (uint)((serial[1] << 24) | (serial[2] << 16) |
                               (serial[3] << 8) | serial[4]);
            byte[] plain = seed == 0
                ? Slice(serial, 5, serial.Length - 5)
                : BogocryptDecrypt(seed, Slice(serial, 5, serial.Length - 5));
            return plain.Length >= 2 &&
                   ((plain[0] << 8) | plain[1]) == ComputeChecksum(serial, plain);
        }

        private static int Bits(
            OakSerialDatabase database, string categoryName, int databaseVersion)
        {
            var category = database.Category(categoryName);
            int bits = category == null ? -1 : category.BitsForVersion(databaseVersion);
            if (bits <= 0)
            {
                throw new InvalidOperationException(
                    "No bit width for " + categoryName +
                    " at database version " + databaseVersion + ".");
            }

            return bits;
        }

        private static byte[] Slice(byte[] data, int offset, int count)
        {
            var result = new byte[count];
            Array.Copy(data, offset, result, 0, count);
            return result;
        }

        // Bogocrypt: XOR with a seeded stream, then rotate.
        // The same transform the BL2/TPS packed items use.
        // The seed shift is arithmetic (signed): with an
        // unsigned shift, every serial whose seed has the top
        // bit set — about half of real BL3/Wonderlands gear —
        // decrypts to garbage and fails its checksum.
        internal static byte[] BogocryptDecrypt(uint seed, byte[] data)
        {
            var temp = (byte[])data.Clone();
            uint xor = (uint)((int)seed >> 5);
            for (int i = 0; i < temp.Length; i++)
            {
                xor = (uint)(((ulong)xor * 0x10A860C1UL) % 0xFFFFFFFBUL);
                temp[i] = (byte)(temp[i] ^ (xor & 0xFF));
            }

            if (temp.Length == 0)
            {
                return temp;
            }

            int right = (int)((seed % 32) % (uint)temp.Length);
            int left = temp.Length - right;
            var result = new byte[temp.Length];
            Array.Copy(temp, left, result, 0, right);
            Array.Copy(temp, 0, result, right, left);
            return result;
        }

        private sealed class BitReader
        {
            private readonly byte[] _Buffer;
            private readonly int _Offset;
            public int Position { get; set; }

            public BitReader(byte[] buffer, int offset)
            {
                this._Buffer = buffer;
                this._Offset = offset;
                this.Position = 0;
            }

            public int Remaining
            {
                get { return (this._Buffer.Length - this._Offset) * 8 - this.Position; }
            }

            public int Read(int bits)
            {
                int result = 0;
                for (int i = 0; i < bits; i++)
                {
                    int byteIndex = this._Offset + (this.Position >> 3);
                    if (byteIndex >= this._Buffer.Length)
                    {
                        throw new InvalidOperationException("Bitstream ended early.");
                    }

                    int bit = (this._Buffer[byteIndex] >> (this.Position & 7)) & 1;
                    result |= bit << i;
                    this.Position++;
                }

                return result;
            }
        }

        private sealed class BitWriter
        {
            private readonly List<byte> _Bytes = new List<byte>();
            private int _Position;

            public void Write(int value, int bits)
            {
                for (int i = 0; i < bits; i++)
                {
                    int byteIndex = this._Position >> 3;
                    while (this._Bytes.Count <= byteIndex)
                    {
                        this._Bytes.Add(0);
                    }

                    if (((value >> i) & 1) != 0)
                    {
                        this._Bytes[byteIndex] =
                            (byte)(this._Bytes[byteIndex] | (1 << (this._Position & 7)));
                    }

                    this._Position++;
                }
            }

            public byte[] ToArray()
            {
                return this._Bytes.ToArray();
            }
        }
    }
}
