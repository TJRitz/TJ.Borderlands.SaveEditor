// Borderlands 3 / Wonderlands inventory serial database
// (2026-12-20). The tables in oak-serial-db-*.json and
// oak-balance-pools-*.json were derived from Terry's own
// installed game data on the Dell: the game's
// InventorySerialNumberDatabase.dat (category -> version/bit
// widths + index -> asset path, in serial order) and the
// balance assets themselves (which part category each balance
// draws from, and which parts/generic parts it references).
// Asset paths are facts about the game data; the loader and
// the plain-name rendering are TJ's.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace TJ.Borderlands.GameInfo.Oak
{
    public sealed class OakSerialCategory
    {
        public string Name { get; set; }
        // (database version from which these bits apply, bits)
        public List<KeyValuePair<int, int>> Versions { get; set; }
        public List<string> Assets { get; set; }

        // Bit width for an index in this category at a given
        // serial database version, or -1 when the category did
        // not exist yet at that version.
        public int BitsForVersion(int databaseVersion)
        {
            int bits = -1;
            foreach (var version in this.Versions)
            {
                if (version.Key <= databaseVersion)
                {
                    bits = version.Value;
                }
            }

            return bits;
        }

        // Serial indices are 1-based; 0 is never a real asset.
        public string AssetPath(int index)
        {
            return index >= 1 && index <= this.Assets.Count
                ? this.Assets[index - 1]
                : null;
        }
    }

    public sealed class OakBalancePool
    {
        public string PartCategory { get; set; }
        public List<int> PartIndices { get; set; }
        public List<int> GenericIndices { get; set; }
    }

    // What a from-scratch weapon serial needs besides its
    // balance and parts: the inventory-data and manufacturer
    // indices the balance asset itself references (2026-12-20,
    // derived from Terry's own Dell game data and validated
    // against real weapons in his saves).
    public sealed class OakWeaponCreateInfo
    {
        public int InventoryDataIndex { get; set; }
        public int ManufacturerIndex { get; set; }
    }

    public sealed class OakSerialDatabase
    {
        private static readonly Dictionary<GameKind, OakSerialDatabase> _Cache =
            new Dictionary<GameKind, OakSerialDatabase>();

        public GameKind Game { get; private set; }
        public Dictionary<string, OakSerialCategory> Categories { get; private set; }
        public Dictionary<int, OakBalancePool> BalancePools { get; private set; }
        public Dictionary<int, OakWeaponCreateInfo> WeaponCreate { get; private set; }
        public int MaxDatabaseVersion { get; private set; }

        public static OakSerialDatabase For(GameKind game)
        {
            lock (_Cache)
            {
                OakSerialDatabase database;
                if (_Cache.TryGetValue(game, out database) == false)
                {
                    database = Load(game);
                    _Cache[game] = database;
                }

                return database;
            }
        }

        private static OakSerialDatabase Load(GameKind game)
        {
            string suffix = game == GameKind.Wonderlands ? "wl" : "bl3";
            var root = LoadResource("oak-serial-db-" + suffix) as JObject;
            var database = new OakSerialDatabase
            {
                Game = game,
                Categories = new Dictionary<string, OakSerialCategory>(),
                BalancePools = new Dictionary<int, OakBalancePool>(),
                WeaponCreate = new Dictionary<int, OakWeaponCreateInfo>(),
            };
            if (root == null)
            {
                return database;
            }

            var cats = root["cats"] as JObject;
            if (cats != null)
            {
                foreach (var property in cats.Properties())
                {
                    var entry = property.Value as JObject;
                    var category = new OakSerialCategory
                    {
                        Name = property.Name,
                        Versions = new List<KeyValuePair<int, int>>(),
                        Assets = new List<string>(),
                    };
                    var versions = entry == null ? null : entry["v"] as JArray;
                    if (versions != null)
                    {
                        foreach (var pair in versions)
                        {
                            var values = pair as JArray;
                            if (values != null && values.Count >= 2)
                            {
                                int version = values[0].Value<int>();
                                int bits = values[1].Value<int>();
                                category.Versions.Add(
                                    new KeyValuePair<int, int>(version, bits));
                                if (version > database.MaxDatabaseVersion)
                                {
                                    database.MaxDatabaseVersion = version;
                                }
                            }
                        }
                    }

                    var assets = entry == null ? null : entry["a"] as JArray;
                    if (assets != null)
                    {
                        foreach (var asset in assets)
                        {
                            string stored = asset.Value<string>() ?? string.Empty;
                            category.Assets.Add(stored.StartsWith("!", StringComparison.Ordinal)
                                ? stored.Substring(1)
                                : "/Game/" + stored);
                        }
                    }

                    database.Categories[category.Name] = category;
                }
            }

            var pools = LoadResource("oak-balance-pools-" + suffix) as JObject;
            if (pools != null)
            {
                foreach (var property in pools.Properties())
                {
                    int balanceIndex;
                    var values = property.Value as JArray;
                    if (int.TryParse(property.Name, out balanceIndex) == false ||
                        values == null || values.Count < 3)
                    {
                        continue;
                    }

                    database.BalancePools[balanceIndex] = new OakBalancePool
                    {
                        PartCategory = values[0].Value<string>(),
                        PartIndices = ReadIndices(values[1] as JArray),
                        GenericIndices = ReadIndices(values[2] as JArray),
                    };
                }
            }

            var create = LoadResource("oak-weapon-create-" + suffix) as JObject;
            if (create != null)
            {
                foreach (var property in create.Properties())
                {
                    int balanceIndex;
                    var values = property.Value as JArray;
                    if (int.TryParse(property.Name, out balanceIndex) == false ||
                        values == null || values.Count < 2)
                    {
                        continue;
                    }

                    database.WeaponCreate[balanceIndex] = new OakWeaponCreateInfo
                    {
                        InventoryDataIndex = values[0].Value<int>(),
                        ManufacturerIndex = values[1].Value<int>(),
                    };
                }
            }

            return database;
        }

        private static List<int> ReadIndices(JArray array)
        {
            var indices = new List<int>();
            if (array != null)
            {
                foreach (var value in array)
                {
                    indices.Add(value.Value<int>());
                }
            }

            return indices;
        }

        private static JToken LoadResource(string name)
        {
            var resource = "TJ.Borderlands.GameInfo.Resources." + name + ".json";
            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream(resource))
            {
                if (stream == null)
                {
                    return null;
                }

                using (var reader = new StreamReader(stream))
                {
                    return JToken.Parse(reader.ReadToEnd());
                }
            }
        }

        public OakSerialCategory Category(string name)
        {
            OakSerialCategory category;
            return name != null && this.Categories.TryGetValue(name, out category)
                ? category
                : null;
        }

        public string AssetPath(string categoryName, int index)
        {
            var category = this.Category(categoryName);
            return category == null ? null : category.AssetPath(index);
        }

        public OakBalancePool PoolForBalance(int balanceIndex)
        {
            OakBalancePool pool;
            return this.BalancePools.TryGetValue(balanceIndex, out pool)
                ? pool
                : null;
        }

        public OakWeaponCreateInfo CreateInfoForBalance(int balanceIndex)
        {
            OakWeaponCreateInfo info;
            return this.WeaponCreate.TryGetValue(balanceIndex, out info)
                ? info
                : null;
        }
    }
}
