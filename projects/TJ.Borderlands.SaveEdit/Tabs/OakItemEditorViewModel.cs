// Borderlands 3 / Wonderlands item part editor (2026-12-20).
// One reusable panel for the backpack (Inventory section)
// and the bank / Lost Loot (Profile section): every item is
// decoded from its serial, shown under a plain name, and its
// level, parts, anointment/enchantment, BL3 Mayhem level and
// Wonderlands Chaos tier (Ascended included) are editable.
// Part pickers list this item's own pool first; anything
// outside the pool is still selectable and only warned about,
// because hybrid gear is the user's call, not the editor's.
// Items that do not decode cleanly (old serial v3, newer
// database, checksum mismatch) are Safe Load rows: shown,
// named as preserved, and never rewritten. Only items the
// user actually changed are re-encoded on save, with seed 0
// and wear/reroll data carried over; untouched items keep
// their exact original bytes.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.Oak;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class OakItemRow : TjPropertyChangedBase
    {
        public void ToggleStatDrawer() { SettingsViewModel.SetStatDrawerOpen(SettingsViewModel.CurrentStatDrawerOpen == false); }
        public OakItemLocation Location { get; set; }
        public int Index { get; set; }
        public string LocationName { get; set; }
        public string DisplayName { get; set; }
        public string DetailText { get; set; }
        public string StatusText { get; set; }
        public OakItemSerial Original { get; set; }
        public OakItemSerial Working { get; set; }
        public string PreserveReason { get; set; }
        // Created or duplicated in this session; appended on
        // save instead of rewriting an existing slot.
        public bool IsNew { get; set; }

        public bool IsEditable
        {
            get { return this.Working != null; }
        }

        public bool IsDirty
        {
            get
            {
                if (this.IsNew == true)
                {
                    return this.Working != null;
                }

                if (this.Original == null || this.Working == null)
                {
                    return false;
                }

                return this.Original.Level != this.Working.Level ||
                       this.Original.RerollCount != this.Working.RerollCount ||
                       this.Original.ChaosTier != this.Working.ChaosTier ||
                       SameIndices(this.Original.PartIndices, this.Working.PartIndices) == false ||
                       SameIndices(this.Original.GenericIndices, this.Working.GenericIndices) == false;
            }
        }

        private static bool SameIndices(List<int> left, List<int> right)
        {
            if ((left == null ? 0 : left.Count) != (right == null ? 0 : right.Count))
            {
                return false;
            }

            for (int i = 0; i < (left == null ? 0 : left.Count); i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }

        public void RefreshStatus()
        {
            this.StatusText = this.IsEditable == false
                ? "Safe Load — Preserved"
                : this.IsNew == true ? "New — Created"
                : this.IsDirty == true ? "Edited" : "Untouched";
            this.NotifyOfPropertyChange(nameof(StatusText));
        }
    }

    internal sealed class OakPartChoice
    {
        public int Index { get; set; }
        public string DisplayName { get; set; }
        public string PoolText { get; set; }
        public bool InPool { get; set; }
        public string EffectText { get; set; }
    }

    internal sealed class OakPartRow : TjPropertyChangedBase
    {
        private OakPartChoice _SelectedChoice;

        public string SlotLabel { get; set; }
        public int Position { get; set; }
        public bool IsGeneric { get; set; }
        public ObservableCollection<OakPartChoice> Choices { get; } =
            new ObservableCollection<OakPartChoice>();
        public Action<OakPartRow> Changed { get; set; }

        public OakPartChoice SelectedChoice
        {
            get { return this._SelectedChoice; }
            set
            {
                if (value != null && this._SelectedChoice != value)
                {
                    this._SelectedChoice = value;
                    this.NotifyOfPropertyChange(nameof(SelectedChoice));
                    this.NotifyOfPropertyChange(nameof(WarningText));
                    this.NotifyOfPropertyChange(nameof(EffectText));
                    if (this.Changed != null)
                    {
                        this.Changed(this);
                    }
                }
            }
        }

        public void SetSelectedSilently(OakPartChoice choice)
        {
            this._SelectedChoice = choice;
            this.NotifyOfPropertyChange(nameof(SelectedChoice));
            this.NotifyOfPropertyChange(nameof(WarningText));
            this.NotifyOfPropertyChange(nameof(EffectText));
        }

        // Plain English: what this part adds to the weapon,
        // updated the moment the picker changes.
        public string EffectText
        {
            get
            {
                return this._SelectedChoice == null
                    ? string.Empty
                    : this._SelectedChoice.EffectText ?? string.Empty;
            }
        }

        public string WarningText
        {
            get
            {
                return this._SelectedChoice != null && this._SelectedChoice.InPool == false
                    ? "Hybrid — Not In This Item's Pool"
                    : string.Empty;
            }
        }
    }

    internal sealed class OakCreateChoice
    {
        public int BalanceIndex { get; set; }
        public string DisplayName { get; set; }
    }

    internal sealed class OakTierChoice
    {
        public int Value { get; set; }
        public string DisplayName { get; set; }
    }

    internal sealed class OakItemEditorViewModel : TjPropertyChangedBase
    {
        private static readonly Dictionary<string, string> _PlainNameCache =
            new Dictionary<string, string>();

        private GameKind _Game = GameKind.Borderlands3;
        private OakItemRow _SelectedItem;
        private string _SummaryText = "No Items Loaded";
        private string _WarningText = string.Empty;
        private OakTierChoice _SelectedMayhem;
        private OakTierChoice _SelectedChaosTier;
        private OakCreateChoice _SelectedCreateChoice;
        private string _StackCountText = "1";
        private OakItemLocation _CreateLocation = OakItemLocation.Backpack;
        private bool _HasSave;

        public string Title { get; set; }

        // Fires when Create / Duplicate / Paste adds a row, so
        // the backpack and bank headers above this panel can
        // refresh their item counts instead of going stale.
        public event System.Action ItemsChanged;

        public ObservableCollection<OakItemRow> Items { get; } =
            new ObservableCollection<OakItemRow>();

        public ObservableCollection<OakPartRow> PartRows { get; } =
            new ObservableCollection<OakPartRow>();

        public ObservableCollection<OakPartRow> GenericRows { get; } =
            new ObservableCollection<OakPartRow>();

        public ObservableCollection<OakTierChoice> MayhemChoices { get; } =
            new ObservableCollection<OakTierChoice>();

        public ObservableCollection<OakTierChoice> ChaosTierChoices { get; } =
            new ObservableCollection<OakTierChoice>();

        public ObservableCollection<OakCreateChoice> CreateChoices { get; } =
            new ObservableCollection<OakCreateChoice>();

        public WeaponCardModel WeaponCard { get; } = new WeaponCardModel();

        public bool ShowWeaponCard
        {
            get { return SettingsViewModel.CurrentShowWeaponCard; }
        }

        public OakItemEditorViewModel(string title)
        {
            this.Title = title;
            this.MayhemChoices.Add(new OakTierChoice { Value = 0, DisplayName = "No Mayhem Part" });
            for (int level = 1; level <= 10; level++)
            {
                this.MayhemChoices.Add(new OakTierChoice
                {
                    Value = level,
                    DisplayName = "Mayhem " + level,
                });
            }

            for (int tier = 0; tier <= 4; tier++)
            {
                this.ChaosTierChoices.Add(new OakTierChoice
                {
                    Value = tier,
                    DisplayName = OakItemSerial.ChaosTierName(tier),
                });
            }
        }

        public bool IsBorderlands3
        {
            get { return this._Game == GameKind.Borderlands3; }
        }

        public bool IsWonderlands
        {
            get { return this._Game == GameKind.Wonderlands; }
        }

        public string GenericLabel
        {
            get { return this.IsWonderlands == true ? "Enchantments" : "Anointments"; }
        }

        // Hybrid stacking, capped at the game's own
        // limits: 63 parts and 15 anointments/enchantments
        // (6-bit part count, 4-bit generic count in the
        // serial). Add and Duplicate stop at the cap and
        // stack counts clamp to the room left, because
        // anything higher would crash the game. The panel
        // says exactly that, plainly.
        public string StackCountText
        {
            get { return this._StackCountText; }
            set
            {
                if (this._StackCountText != value)
                {
                    this._StackCountText = value;
                    this.NotifyOfPropertyChange(nameof(StackCountText));
                }
            }
        }

        private long StackCount
        {
            get
            {
                long count;
                return long.TryParse(
                           (this._StackCountText ?? string.Empty).Trim(),
                           out count) == true && count > 0
                    ? count
                    : 1;
            }
        }

        public bool CanAddPart
        {
            get
            {
                return this.HasEditableSelection == true &&
                       this._SelectedItem.Working.PartIndices.Count <
                           OakSerialCodec.MaxPartCount;
            }
        }

        public bool CanAddGeneric
        {
            get
            {
                return this.HasEditableSelection == true &&
                       this._SelectedItem.Working.GenericIndices.Count <
                           OakSerialCodec.MaxGenericCount;
            }
        }

        public string AddGenericLabel
        {
            get
            {
                return this.IsWonderlands == true
                    ? "Add Enchantment"
                    : "Add Anointment";
            }
        }

        public void AddGenericPart()
        {
            if (this.CanAddGeneric == false)
            {
                return;
            }

            var item = this._SelectedItem.Working;
            var database = OakSerialDatabase.For(this._Game);
            var pool = database.PoolForBalance(item.BalanceIndex);
            int chosen = -1;
            // Stacking: adding again duplicates the last
            // anointment/enchantment already on the item, so
            // the same one can be stacked as deep as the
            // format holds; the picker can change any copy.
            for (int i = item.GenericIndices.Count - 1; i >= 0; i--)
            {
                string existing = database.AssetPath(
                    "InventoryGenericPartData", item.GenericIndices[i]);
                if (OakItemNames.IsMayhemGenericPart(existing) == false)
                {
                    chosen = item.GenericIndices[i];
                    break;
                }
            }
            if (pool != null)
            {
                foreach (int index in pool.GenericIndices)
                {
                    string path = database.AssetPath(
                        "InventoryGenericPartData", index);
                    if (path != null &&
                        OakItemNames.IsMayhemGenericPart(path) == false)
                    {
                        chosen = index;
                        break;
                    }
                }
            }

            if (chosen < 0)
            {
                var category = database.Category("InventoryGenericPartData");
                if (category != null)
                {
                    for (int index = 1; index <= category.Assets.Count; index++)
                    {
                        if (OakItemNames.IsMayhemGenericPart(
                                category.Assets[index - 1]) == false)
                        {
                            chosen = index;
                            break;
                        }
                    }
                }
            }

            if (chosen > 0)
            {
                long room = OakSerialCodec.MaxGenericCount -
                            item.GenericIndices.Count;
                long add = Math.Min(this.StackCount, room);
                for (long i = 0; i < add; i++)
                {
                    item.GenericIndices.Add(chosen);
                }

                this.RebuildEditor();
                this.RefreshAfterEdit();
            }
        }

        public void RemoveGenericPart(OakPartRow row)
        {
            if (this.HasEditableSelection == false || row == null)
            {
                return;
            }

            this.GenericRows.Remove(row);
            this.ApplyGenericRows();
            this.RebuildEditor();
            this.RefreshAfterEdit();
        }

        public void AddPart()
        {
            if (this.CanAddPart == false)
            {
                return;
            }

            var item = this._SelectedItem.Working;
            int chosen = item.PartIndices.Count > 0
                ? item.PartIndices[item.PartIndices.Count - 1]
                : -1;
            if (chosen < 0)
            {
                var database = OakSerialDatabase.For(this._Game);
                var pool = database.PoolForBalance(item.BalanceIndex);
                if (pool != null && pool.PartIndices.Count > 0)
                {
                    chosen = pool.PartIndices[0];
                }
            }

            if (chosen > 0)
            {
                long room = OakSerialCodec.MaxPartCount -
                            item.PartIndices.Count;
                long add = Math.Min(this.StackCount, room);
                for (long i = 0; i < add; i++)
                {
                    item.PartIndices.Add(chosen);
                }

                this.RebuildEditor();
                this.RefreshAfterEdit();
            }
        }

        public void DuplicatePart(OakPartRow row)
        {
            if (this.HasEditableSelection == false || row == null ||
                row.SelectedChoice == null)
            {
                return;
            }

            var item = this._SelectedItem.Working;
            if (row.IsGeneric == true)
            {
                long room = OakSerialCodec.MaxGenericCount -
                            item.GenericIndices.Count;
                long add = Math.Min(this.StackCount, room);
                for (long i = 0; i < add; i++)
                {
                    item.GenericIndices.Add(row.SelectedChoice.Index);
                }
            }
            else
            {
                long room = OakSerialCodec.MaxPartCount -
                            item.PartIndices.Count;
                long add = Math.Min(this.StackCount, room);
                int insertAt = Math.Min(
                    row.Position + 1, item.PartIndices.Count);
                for (long i = 0; i < add; i++)
                {
                    item.PartIndices.Insert(insertAt, row.SelectedChoice.Index);
                }
            }

            this.RebuildEditor();
            this.RefreshAfterEdit();
        }

        public void RemovePart(OakPartRow row)
        {
            if (this.HasEditableSelection == false || row == null ||
                row.IsGeneric == true)
            {
                return;
            }

            var item = this._SelectedItem.Working;
            if (row.Position >= 0 &&
                row.Position < item.PartIndices.Count)
            {
                item.PartIndices.RemoveAt(row.Position);
                this.RebuildEditor();
                this.RefreshAfterEdit();
            }
        }

        public string SummaryText
        {
            get { return this._SummaryText; }
            private set
            {
                if (this._SummaryText != value)
                {
                    this._SummaryText = value;
                    this.NotifyOfPropertyChange(nameof(SummaryText));
                }
            }
        }

        public string WarningText
        {
            get { return this._WarningText; }
            private set
            {
                if (this._WarningText != value)
                {
                    this._WarningText = value;
                    this.NotifyOfPropertyChange(nameof(WarningText));
                }
            }
        }

        public OakItemRow SelectedItem
        {
            get { return this._SelectedItem; }
            set
            {
                if (this._SelectedItem != value)
                {
                    this._SelectedItem = value;
                    this.NotifyOfPropertyChange(nameof(SelectedItem));
                    this.RebuildEditor();
                }
            }
        }

        public bool HasEditableSelection
        {
            get { return this._SelectedItem != null && this._SelectedItem.IsEditable; }
        }

        public string SelectedName
        {
            get
            {
                return this._SelectedItem == null
                    ? "Select An Item To Edit Its Parts"
                    : this._SelectedItem.DisplayName;
            }
        }

        public string SelectedDetail
        {
            get
            {
                if (this._SelectedItem == null)
                {
                    return string.Empty;
                }

                if (this._SelectedItem.IsEditable == false)
                {
                    return this._SelectedItem.PreserveReason +
                           ". Its Bytes Stay Exactly As Stored.";
                }

                var item = this._SelectedItem.Working;
                string wear = item.ExtraBytes == null || item.ExtraBytes.Length == 0
                    ? "No Wear Data"
                    : item.ExtraBytes.Length + " Wear Byte(s) Preserved";
                return "Serial Version " + item.SerialVersion +
                       " · Database Version " + item.DatabaseVersion +
                       " · " + wear +
                       " · Plain Names Come From The Game's Own Asset Names, " +
                       "Not The Generated Prefix/Suffix Name.";
            }
        }

        public int SelectedLevel
        {
            get
            {
                return this.HasEditableSelection == true
                    ? this._SelectedItem.Working.Level
                    : 0;
            }
            set
            {
                if (this.HasEditableSelection == true)
                {
                    int clamped = Math.Max(0, Math.Min(127, value));
                    if (this._SelectedItem.Working.Level != clamped)
                    {
                        this._SelectedItem.Working.Level = clamped;
                        this.NotifyOfPropertyChange(nameof(SelectedLevel));
                        this.RefreshAfterEdit();
                    }
                }
            }
        }

        public int SelectedRerollCount
        {
            get
            {
                return this.HasEditableSelection == true
                    ? this._SelectedItem.Working.RerollCount
                    : 0;
            }
            set
            {
                if (this.HasEditableSelection == true)
                {
                    int clamped = Math.Max(0, Math.Min(255, value));
                    if (this._SelectedItem.Working.RerollCount != clamped)
                    {
                        this._SelectedItem.Working.RerollCount = clamped;
                        this.NotifyOfPropertyChange(nameof(SelectedRerollCount));
                        this.RefreshAfterEdit();
                    }
                }
            }
        }

        public OakTierChoice SelectedMayhem
        {
            get { return this._SelectedMayhem; }
            set
            {
                if (value != null && this._SelectedMayhem != value)
                {
                    this._SelectedMayhem = value;
                    this.NotifyOfPropertyChange(nameof(SelectedMayhem));
                    this.ApplyGenericRows();
                }
            }
        }

        public OakTierChoice SelectedChaosTier
        {
            get { return this._SelectedChaosTier; }
            set
            {
                if (value != null && this._SelectedChaosTier != value)
                {
                    this._SelectedChaosTier = value;
                    this.NotifyOfPropertyChange(nameof(SelectedChaosTier));
                    if (this.HasEditableSelection == true &&
                        this._SelectedItem.Working.ChaosTier != value.Value)
                    {
                        this._SelectedItem.Working.ChaosTier = value.Value;
                        this.RefreshAfterEdit();
                    }
                }
            }
        }

        public OakCreateChoice SelectedCreateChoice
        {
            get { return this._SelectedCreateChoice; }
            set
            {
                if (this._SelectedCreateChoice != value)
                {
                    this._SelectedCreateChoice = value;
                    this.NotifyOfPropertyChange(nameof(SelectedCreateChoice));
                    this.NotifyOfPropertyChange(nameof(CanCreateWeapon));
            this.NotifyOfPropertyChange(nameof(CanPasteCode));
                }
            }
        }

        public bool CanCreateWeapon
        {
            get { return this._HasSave && this._SelectedCreateChoice != null; }
        }

        public bool CanDuplicate
        {
            get { return this.HasEditableSelection; }
        }

        // Create a brand-new weapon from nothing (2026-12-20):
        // the balance's own inventory data and manufacturer,
        // one part per part type from the balance's own pool
        // (common parts first), no anointment/enchantment, at
        // the selected item's level. Every part stays editable
        // in the panel below before saving.
        public void CreateWeapon()
        {
            if (this.CanCreateWeapon == false)
            {
                return;
            }

            int level = this.HasEditableSelection == true
                ? this._SelectedItem.Working.Level
                : 1;
            var serial = OakSerialCodec.CreateWeapon(
                this._Game, this._SelectedCreateChoice.BalanceIndex, level);
            if (serial == null)
            {
                return;
            }

            this.AddNewRow(serial);
        }

        public void DuplicateSelected()
        {
            if (this.CanDuplicate == false)
            {
                return;
            }

            this.AddNewRow(this._SelectedItem.Working.Clone());
        }

        // Copy Code / Paste Code (2026-12-24): the selected
        // item's exact serial bytes as a BL3(...)/WL(...)
        // code anyone can paste into their own backpack or
        // bank. Untouched items copy their stored bytes
        // exactly; edited items copy the re-encoded serial
        // saving would write. Paste validates every code
        // through the serial codec before adding anything,
        // so a bad or wrong-game code changes nothing.
        public bool CanCopyCode
        {
            get { return this.HasEditableSelection; }
        }

        public bool CanPasteCode
        {
            get { return this._HasSave; }
        }

        public void CopyCode()
        {
            if (this.CanCopyCode == false)
            {
                return;
            }

            var row = this._SelectedItem;
            byte[] serialBytes = row.IsDirty == false &&
                                 row.Original != null &&
                                 row.Original.OriginalBytes != null
                ? row.Original.OriginalBytes
                : OakSerialCodec.EncodeEdited(row.Working);
            BackpackViewModel.CopyTextToClipboard(
                SerialShareCodes.MakeOakCode(this._Game, serialBytes));
            this.WarningText = string.Empty;
        }

        public void PasteCode()
        {
            if (this.CanPasteCode == false)
            {
                return;
            }

            string text;
            if (TjClipboard.GetText(out text) != TjClipboard.Result.Success)
            {
                this.WarningText = "Clipboard failure — nothing was pasted.";
                return;
            }

            OakItemSerial[] items;
            string error;
            if (SerialShareCodes.TryParseOakCodes(
                    this._Game, text, out items, out error) == false)
            {
                this.WarningText = error + " Nothing was added.";
                return;
            }

            foreach (var item in items)
            {
                this.AddNewRow(item);
            }

            this.WarningText = string.Empty;
        }

        private void AddNewRow(OakItemSerial serial)
        {
            var row = new OakItemRow
            {
                Location = this._CreateLocation,
                Index = -1,
                LocationName = LocationDisplayName(this._CreateLocation),
                Original = null,
                Working = serial,
                IsNew = true,
                DisplayName = ItemDisplayName(serial),
                DetailText = LocationDisplayName(this._CreateLocation) +
                             " · Level " + serial.Level + " · Created In The Editor",
            };
            row.RefreshStatus();
            this.Items.Add(row);
            this.SelectedItem = row;
            this.RefreshSummaryText();
            this.NotifyOfPropertyChange(nameof(CanDuplicate));
            this.NotifyOfPropertyChange(nameof(CanCopyCode));
            var handler = this.ItemsChanged;
            if (handler != null)
            {
                handler();
            }
        }

        private void RefreshSummaryText()
        {
            int editable = 0;
            int preserved = 0;
            foreach (var row in this.Items)
            {
                if (row.Working == null)
                {
                    preserved++;
                }
                else
                {
                    editable++;
                }
            }

            this.SummaryText =
                this.Items.Count + " Item(s) · " + editable +
                " Decoded And Editable · " + preserved +
                " Safe Load Preserved Untouched. Only Items You " +
                "Change Are Rewritten; Everything Else Keeps Its " +
                "Exact Original Bytes.";
        }

        public void ImportData(
            OakSaveFile save,
            IList<OakItemLocation> locations,
            IDictionary<int, string> equippedSlotByIndex)
        {
            this._Game = save.Game == OakGame.Wonderlands
                ? GameKind.Wonderlands
                : GameKind.Borderlands3;
            this.NotifyOfPropertyChange(nameof(IsBorderlands3));
            this.NotifyOfPropertyChange(nameof(IsWonderlands));
            this.NotifyOfPropertyChange(nameof(GenericLabel));
            this._HasSave = true;
            this._CreateLocation = locations != null && locations.Count > 0
                ? locations[0]
                : OakItemLocation.Backpack;
            this.BuildCreateChoices();
            this.Items.Clear();
            this._SelectedItem = null;

            int editable = 0;
            int preserved = 0;
            foreach (var location in locations)
            {
                foreach (var entry in save.GetItems(location))
                {
                    string reason;
                    var decoded = OakSerialCodec.TryDecode(
                        this._Game, entry.SerialBytes, out reason);
                    var row = new OakItemRow
                    {
                        Location = location,
                        Index = entry.Index,
                        LocationName = LocationDisplayName(location),
                        Original = decoded,
                        Working = decoded == null ? null : decoded.Clone(),
                        PreserveReason = reason,
                    };
                    if (decoded == null)
                    {
                        preserved++;
                        row.DisplayName = "Preserved Item " + (entry.Index + 1);
                        row.DetailText = row.LocationName + " · " + reason;
                    }
                    else
                    {
                        editable++;
                        row.DisplayName = ItemDisplayName(decoded);
                        row.DetailText = ItemDetailText(
                            decoded, row.LocationName,
                            equippedSlotByIndex, entry.Index);
                    }

                    row.RefreshStatus();
                    this.Items.Add(row);
                }
            }

            this.RefreshSummaryText();
            this.NotifyOfPropertyChange(nameof(SelectedItem));
            this.RebuildEditor();
            if (this.Items.Count > 0)
            {
                this.SelectedItem = this.Items[0];
            }
        }

        private void BuildCreateChoices()
        {
            this.CreateChoices.Clear();
            var database = OakSerialDatabase.For(this._Game);
            var choices = new List<OakCreateChoice>();
            foreach (var pair in database.WeaponCreate)
            {
                string balancePath = database.AssetPath(
                    "InventoryBalanceData", pair.Key);
                if (balancePath == null ||
                    database.PoolForBalance(pair.Key) == null)
                {
                    continue;
                }

                string manufacturer = OakItemNames.ManufacturerPlainName(
                    database.AssetPath("ManufacturerData", pair.Value.ManufacturerIndex));
                string plain = OakItemNames.BalancePlainName(balancePath);
                choices.Add(new OakCreateChoice
                {
                    BalanceIndex = pair.Key,
                    DisplayName = plain.StartsWith(
                        manufacturer, StringComparison.OrdinalIgnoreCase) == true
                        ? plain
                        : manufacturer + " " + plain,
                });
            }

            choices.Sort((left, right) => string.Compare(
                left.DisplayName, right.DisplayName,
                StringComparison.OrdinalIgnoreCase));
            foreach (var choice in choices)
            {
                this.CreateChoices.Add(choice);
            }

            this._SelectedCreateChoice = this.CreateChoices.Count > 0
                ? this.CreateChoices[0]
                : null;
            this.NotifyOfPropertyChange(nameof(SelectedCreateChoice));
            this.NotifyOfPropertyChange(nameof(CanCreateWeapon));
            this.NotifyOfPropertyChange(nameof(CanPasteCode));
        }

        public void ExportData(OakSaveFile save)
        {
            foreach (var row in this.Items)
            {
                if (row.IsNew == true)
                {
                    // Append exactly once: the row becomes an
                    // existing item at its new index, so saving
                    // again (or the unsaved-changes guard hashing
                    // the save) rewrites that slot instead of
                    // appending a second copy.
                    row.Index = save.AddItem(
                        row.Location,
                        OakSerialCodec.EncodeEdited(row.Working));
                    row.Original = row.Working.Clone();
                    row.IsNew = false;
                    row.RefreshStatus();
                }
                else if (row.IsDirty == true)
                {
                    save.SetItemSerial(
                        row.Location, row.Index,
                        OakSerialCodec.EncodeEdited(row.Working));
                }
            }
        }

        public void ClearData()
        {
            this._HasSave = false;
            this.CreateChoices.Clear();
            this._SelectedCreateChoice = null;
            this.NotifyOfPropertyChange(nameof(SelectedCreateChoice));
            this.NotifyOfPropertyChange(nameof(CanCreateWeapon));
            this.NotifyOfPropertyChange(nameof(CanPasteCode));
            this.Items.Clear();
            this._SelectedItem = null;
            this.SummaryText = "No Items Loaded";
            this.NotifyOfPropertyChange(nameof(SelectedItem));
            this.RebuildEditor();
        }

        private static string LocationDisplayName(OakItemLocation location)
        {
            switch (location)
            {
                case OakItemLocation.Bank: return "Bank";
                case OakItemLocation.LostLoot: return "Lost Loot";
                default: return "Backpack";
            }
        }

        private static string ItemDisplayName(OakItemSerial item)
        {
            string manufacturer = item.ManufacturerName;
            string plain = item.PlainName;
            if (string.IsNullOrEmpty(manufacturer) == true ||
                manufacturer == "Unknown Manufacturer" ||
                plain.StartsWith(manufacturer, StringComparison.OrdinalIgnoreCase) == true)
            {
                return plain;
            }

            return manufacturer + " " + plain;
        }

        private string ItemDetailText(
            OakItemSerial item, string locationName,
            IDictionary<int, string> equippedSlotByIndex, int index)
        {
            var parts = new List<string>
            {
                locationName,
                "Level " + item.Level,
            };
            string slot;
            if (equippedSlotByIndex != null &&
                equippedSlotByIndex.TryGetValue(index, out slot) == true)
            {
                parts.Add("Equipped: " + slot);
            }

            if (this._Game == GameKind.Borderlands3 && item.MayhemLevel > 0)
            {
                parts.Add("Mayhem " + item.MayhemLevel);
            }

            if (this._Game == GameKind.Wonderlands && item.ChaosTier > 0)
            {
                parts.Add(OakItemSerial.ChaosTierName(item.ChaosTier));
            }

            var database = OakSerialDatabase.For(this._Game);
            foreach (int genericIndex in item.GenericIndices)
            {
                string path = database.AssetPath(
                    "InventoryGenericPartData", genericIndex);
                if (OakItemNames.IsMayhemGenericPart(path) == false)
                {
                    parts.Add(OakItemNames.GenericPartPlainName(path));
                }
            }

            return string.Join(" · ", parts.ToArray());
        }

        private void RebuildEditor()
        {
            this.PartRows.Clear();
            this.GenericRows.Clear();
            this.WarningText = string.Empty;
            this.NotifyOfPropertyChange(nameof(HasEditableSelection));
            this.NotifyOfPropertyChange(nameof(CanDuplicate));
            this.NotifyOfPropertyChange(nameof(CanCopyCode));
            this.NotifyOfPropertyChange(nameof(CanAddGeneric));
            this.NotifyOfPropertyChange(nameof(CanAddPart));
            this.NotifyOfPropertyChange(nameof(AddGenericLabel));
            this.NotifyOfPropertyChange(nameof(SelectedName));
            this.NotifyOfPropertyChange(nameof(SelectedDetail));
            this.NotifyOfPropertyChange(nameof(SelectedLevel));
            this.NotifyOfPropertyChange(nameof(SelectedRerollCount));

            if (this.HasEditableSelection == false)
            {
                this.RefreshWeaponCard();
                this._SelectedMayhem = this.MayhemChoices[0];
                this._SelectedChaosTier = this.ChaosTierChoices[0];
                this.NotifyOfPropertyChange(nameof(SelectedMayhem));
                this.NotifyOfPropertyChange(nameof(SelectedChaosTier));
                return;
            }

            var item = this._SelectedItem.Working;
            var database = OakSerialDatabase.For(this._Game);
            var pool = database.PoolForBalance(item.BalanceIndex);
            var poolParts = new HashSet<int>(
                pool == null ? new List<int>() : pool.PartIndices);
            var poolGenerics = new HashSet<int>(
                pool == null ? new List<int>() : pool.GenericIndices);

            for (int i = 0; i < item.PartIndices.Count; i++)
            {
                int current = item.PartIndices[i];
                string currentPath = database.AssetPath(item.PartCategory, current);
                string typeName = OakItemNames.PartTypeName(currentPath);
                var row = new OakPartRow
                {
                    Position = i,
                    IsGeneric = false,
                    SlotLabel = (typeName.Length > 0 ? typeName : "Part") +
                                " " + (i + 1),
                    Changed = this.OnPartRowChanged,
                };
                foreach (var choice in this.BuildPartChoices(
                             item.PartCategory, current, typeName, poolParts))
                {
                    row.Choices.Add(choice);
                }

                row.SetSelectedSilently(FindChoice(row.Choices, current));
                this.PartRows.Add(row);
            }

            int genericPosition = 0;
            foreach (int genericIndex in item.GenericIndices)
            {
                string path = database.AssetPath(
                    "InventoryGenericPartData", genericIndex);
                if (OakItemNames.IsMayhemGenericPart(path) == true)
                {
                    continue;
                }

                var row = new OakPartRow
                {
                    Position = genericPosition++,
                    IsGeneric = true,
                    SlotLabel = (this.IsWonderlands == true
                        ? "Enchantment "
                        : "Anointment ") + genericPosition,
                    Changed = this.OnPartRowChanged,
                };
                foreach (var choice in this.BuildGenericChoices(
                             genericIndex, poolGenerics))
                {
                    row.Choices.Add(choice);
                }

                row.SetSelectedSilently(FindChoice(row.Choices, genericIndex));
                this.GenericRows.Add(row);
            }

            this._SelectedMayhem = this.MayhemChoices[
                Math.Max(0, Math.Min(10, item.MayhemLevel))];
            this.NotifyOfPropertyChange(nameof(SelectedMayhem));
            int tier = item.ChaosTier < 0 ? 0 : Math.Min(4, item.ChaosTier);
            this._SelectedChaosTier = this.ChaosTierChoices[tier];
            this.NotifyOfPropertyChange(nameof(SelectedChaosTier));
            this.RefreshWarning();
            this.RefreshWeaponCard();
        }

        // Standardized weapon-card sidebar: what every part
        // adds, duplicates counted, before loading the game.
        private void RefreshWeaponCard()
        {
            this.WeaponCard.GameKey = this.IsWonderlands == true ? "wl" : "bl3";
            if (this.HasEditableSelection == false)
            {
                this.WeaponCard.Clear(
                    "Weapon Card",
                    this.IsWonderlands == true ? "Wonderlands" : "Borderlands 3",
                    "Select an item to see what its parts add.");
                return;
            }

            var item = this._SelectedItem.Working;
            this.WeaponCard.Clear(
                this._SelectedItem.DisplayName,
                (this.IsWonderlands == true ? "Wonderlands" : "Borderlands 3") +
                " · Level " + item.Level,
                "What each part adds, in plain English, before you load into the game. " +
                "Exact card numbers need the game's part formulas, which are not " +
                "extracted for this game yet, so no number here is invented.");
            this.WeaponCard.Add("Item Level", item.Level.ToString(),
                "Higher level scales the item's damage and stats.");
            if (this.IsWonderlands == true)
            {
                this.WeaponCard.Add("Chaos Tier",
                    OakItemSerial.ChaosTierName(item.ChaosTier),
                    "Higher Chaos tiers raise stats; Ascended is the top tier.");
            }
            else if (item.MayhemLevel > 0)
            {
                this.WeaponCard.Add("Mayhem Level", item.MayhemLevel.ToString(),
                    "Mayhem scales enemy health and loot quality.");
            }

            var counts = new Dictionary<string, int>();
            var effects = new Dictionary<string, string>();
            foreach (var row in this.PartRows)
            {
                if (row.SelectedChoice == null) continue;
                string name = row.SelectedChoice.DisplayName;
                counts[name] = counts.ContainsKey(name) == true ? counts[name] + 1 : 1;
                effects[name] = row.SelectedChoice.EffectText;
            }

            foreach (var pair in counts)
            {
                this.WeaponCard.Add(
                    pair.Key,
                    pair.Value > 1 ? "x" + pair.Value : "1",
                    effects[pair.Key] +
                    (pair.Value > 1
                        ? " Stacked " + pair.Value + " times, so that effect stacks " +
                          pair.Value + " times."
                        : string.Empty));
            }

            foreach (var row in this.GenericRows)
            {
                if (row.SelectedChoice == null) continue;
                this.WeaponCard.Add(
                    row.SelectedChoice.DisplayName, "1",
                    row.SelectedChoice.EffectText);
            }
        }

        private List<OakPartChoice> BuildPartChoices(
            string categoryName, int current, string typeName,
            HashSet<int> poolParts)
        {
            var database = OakSerialDatabase.For(this._Game);
            var category = database.Category(categoryName);
            var choices = new List<OakPartChoice>();
            if (category == null)
            {
                return choices;
            }

            // Pool parts of this slot type first, then the rest
            // of the pool, then hybrid parts of this type, then
            // everything else in the category. The current part
            // always appears, pool or not.
            var ranked = new List<KeyValuePair<int, OakPartChoice>>();
            for (int index = 1; index <= category.Assets.Count; index++)
            {
                string path = category.Assets[index - 1];
                bool inPool = poolParts.Contains(index) || index == current && poolParts.Count == 0;
                bool sameType = typeName.Length > 0 &&
                    OakItemNames.PartTypeName(path) == typeName;
                int rank = inPool == true
                    ? (sameType == true ? 0 : 1)
                    : (sameType == true ? 2 : 3);
                if (index == current)
                {
                    rank = -1;
                }

                ranked.Add(new KeyValuePair<int, OakPartChoice>(rank, new OakPartChoice
                {
                    Index = index,
                    DisplayName = CachedPartName(categoryName, path),
                    EffectText = OakItemNames.PartEffectText(path),
                    InPool = poolParts.Contains(index),
                    PoolText = poolParts.Contains(index) == true
                        ? "In This Item's Pool"
                        : "Hybrid — Not In This Item's Pool",
                }));
            }

            ranked.Sort((left, right) =>
            {
                int byRank = left.Key.CompareTo(right.Key);
                return byRank != 0
                    ? byRank
                    : string.Compare(
                        left.Value.DisplayName, right.Value.DisplayName,
                        StringComparison.OrdinalIgnoreCase);
            });
            foreach (var pair in ranked)
            {
                choices.Add(pair.Value);
            }

            return choices;
        }

        private List<OakPartChoice> BuildGenericChoices(
            int current, HashSet<int> poolGenerics)
        {
            var database = OakSerialDatabase.For(this._Game);
            var category = database.Category("InventoryGenericPartData");
            var choices = new List<OakPartChoice>();
            if (category == null)
            {
                return choices;
            }

            var ranked = new List<KeyValuePair<int, OakPartChoice>>();
            for (int index = 1; index <= category.Assets.Count; index++)
            {
                string path = category.Assets[index - 1];
                if (OakItemNames.IsMayhemGenericPart(path) == true)
                {
                    continue;
                }

                int rank = index == current
                    ? -1
                    : poolGenerics.Contains(index) == true ? 0 : 1;
                ranked.Add(new KeyValuePair<int, OakPartChoice>(rank, new OakPartChoice
                {
                    Index = index,
                    DisplayName = CachedGenericName(path),
                    EffectText = OakItemNames.GenericEffectText(
                        path, this.IsWonderlands),
                    InPool = poolGenerics.Contains(index),
                    PoolText = poolGenerics.Contains(index) == true
                        ? "In This Item's Pool"
                        : "Hybrid — Not In This Item's Pool",
                }));
            }

            ranked.Sort((left, right) =>
            {
                int byRank = left.Key.CompareTo(right.Key);
                return byRank != 0
                    ? byRank
                    : string.Compare(
                        left.Value.DisplayName, right.Value.DisplayName,
                        StringComparison.OrdinalIgnoreCase);
            });
            foreach (var pair in ranked)
            {
                choices.Add(pair.Value);
            }

            return choices;
        }

        private static OakPartChoice FindChoice(
            ObservableCollection<OakPartChoice> choices, int index)
        {
            foreach (var choice in choices)
            {
                if (choice.Index == index)
                {
                    return choice;
                }
            }

            return choices.Count > 0 ? choices[0] : null;
        }

        private static string CachedPartName(string categoryName, string path)
        {
            string key = "P|" + categoryName + "|" + path;
            string name;
            if (_PlainNameCache.TryGetValue(key, out name) == false)
            {
                name = OakItemNames.PartPlainName(categoryName, path);
                _PlainNameCache[key] = name;
            }

            return name;
        }

        private static string CachedGenericName(string path)
        {
            string key = "G|" + path;
            string name;
            if (_PlainNameCache.TryGetValue(key, out name) == false)
            {
                name = OakItemNames.GenericPartPlainName(path);
                _PlainNameCache[key] = name;
            }

            return name;
        }

        private void OnPartRowChanged(OakPartRow row)
        {
            if (this.HasEditableSelection == false || row.SelectedChoice == null)
            {
                return;
            }

            if (row.IsGeneric == true)
            {
                this.ApplyGenericRows();
            }
            else if (row.Position < this._SelectedItem.Working.PartIndices.Count)
            {
                this._SelectedItem.Working.PartIndices[row.Position] =
                    row.SelectedChoice.Index;
                this.RefreshAfterEdit();
            }
        }

        private void ApplyGenericRows()
        {
            if (this.HasEditableSelection == false)
            {
                return;
            }

            var item = this._SelectedItem.Working;
            var database = OakSerialDatabase.For(this._Game);
            int mayhemPosition = -1;
            for (int i = 0; i < item.GenericIndices.Count; i++)
            {
                string path = database.AssetPath(
                    "InventoryGenericPartData", item.GenericIndices[i]);
                if (OakItemNames.IsMayhemGenericPart(path) == true)
                {
                    mayhemPosition = i;
                }
            }

            var rebuilt = new List<int>();
            foreach (var row in this.GenericRows)
            {
                if (row.SelectedChoice != null)
                {
                    rebuilt.Add(row.SelectedChoice.Index);
                }
            }

            int mayhemLevel = this._SelectedMayhem == null
                ? 0
                : this._SelectedMayhem.Value;
            if (mayhemLevel > 0)
            {
                int mayhemIndex = FindMayhemGenericIndex(database, mayhemLevel);
                if (mayhemIndex > 0)
                {
                    int insertAt = mayhemPosition < 0
                        ? rebuilt.Count
                        : Math.Min(mayhemPosition, rebuilt.Count);
                    rebuilt.Insert(insertAt, mayhemIndex);
                }
            }

            item.GenericIndices = rebuilt;
            this.RefreshAfterEdit();
        }

        private static int FindMayhemGenericIndex(
            OakSerialDatabase database, int level)
        {
            var category = database.Category("InventoryGenericPartData");
            if (category == null)
            {
                return -1;
            }

            for (int index = 1; index <= category.Assets.Count; index++)
            {
                if (OakItemNames.MayhemLevelOfGenericPart(
                        category.Assets[index - 1]) == level)
                {
                    return index;
                }
            }

            return -1;
        }

        private void RefreshAfterEdit()
        {
            if (this._SelectedItem != null)
            {
                this._SelectedItem.RefreshStatus();
                if (this._SelectedItem.IsEditable == true)
                {
                    this._SelectedItem.DetailText = ItemDetailText(
                        this._SelectedItem.Working,
                        this._SelectedItem.LocationName, null,
                        this._SelectedItem.Index);
                    this._SelectedItem.NotifyOfPropertyChange(
                        nameof(OakItemRow.DetailText));
                }
            }

            this.RefreshWarning();
            this.RefreshWeaponCard();
        }

        private void RefreshWarning()
        {
            this.NotifyOfPropertyChange(nameof(CanAddGeneric));
            this.NotifyOfPropertyChange(nameof(CanAddPart));
            int hybrids = 0;
            foreach (var row in this.PartRows)
            {
                if (row.SelectedChoice != null && row.SelectedChoice.InPool == false)
                {
                    hybrids++;
                }
            }

            foreach (var row in this.GenericRows)
            {
                if (row.SelectedChoice != null && row.SelectedChoice.InPool == false)
                {
                    hybrids++;
                }
            }

            string stacking = this.HasEditableSelection == false
                ? string.Empty
                : "Hybrid Stacking: Add, Duplicate And Remove Parts And " +
                  (this.IsWonderlands == true ? "Enchantments" : "Anointments") +
                  " Freely, Duplicates Included — Stack Barrels On " +
                  "Barrels. The Game Caps This At " +
                  OakSerialCodec.MaxPartCount + " Parts And " +
                  OakSerialCodec.MaxGenericCount + " " +
                  (this.IsWonderlands == true ? "Enchantments" : "Anointments") +
                  ", So The Editor Stops There. Anything Higher " +
                  "Would Crash The Game. " +
                  "This Item Carries " +
                  this._SelectedItem.Working.PartIndices.Count + " Part(s) And " +
                  this.GenericRows.Count + " " +
                  (this.IsWonderlands == true ? "Enchantment(s)." : "Anointment(s).");
            this.WarningText = hybrids == 0
                ? stacking
                : hybrids + " Hybrid Part(s) Outside This Item's Pool. " +
                  "That Is A Warning, Not A Block — The Game May " +
                  "Show Odd Stats Or Names On Hybrid Gear. " + stacking;
        }
    }
}
