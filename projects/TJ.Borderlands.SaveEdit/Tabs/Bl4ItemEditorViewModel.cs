// Borderlands 4 item part editor (2026-12-20): select an
// item in Inventory or the Profile bank and edit its level
// and parts in plain terms. Labels are honest about the
// evidence: the donated-save corpus proves the header
// (item type id, level) and numbered part slots with ids,
// but no id -> name table exists without Borderlands 4
// game data TJ does not have yet, so parts read Part 1,
// Part 2 ... with their ids instead of invented names, and
// manufacturer / rarity are not guessed at. Every edit is
// gated by Oak2Item's decode -> encode -> decode
// round-trip; a refused edit leaves the serial untouched
// and says why.

using System;
using System.Collections.ObjectModel;
using System.Globalization;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class Bl4PartRow : TjPropertyChangedBase
    {
        private readonly Bl4ItemEditorViewModel _Owner;
        private int _PartId;
        private int _Value;
        private string _ValuesText = string.Empty;

        public Bl4PartRow(Bl4ItemEditorViewModel owner, int ordinal, Oak2ItemPart part)
        {
            this._Owner = owner;
            this.Ordinal = ordinal;
            this._PartId = (int)part.PartId;
            this.Kind = part.Kind;
            this._Value = (int)part.Value;
            if (part.Values != null)
            {
                var values = new string[part.Values.Count];
                for (int i = 0; i < part.Values.Count; i++)
                {
                    values[i] = part.Values[i].Value.ToString(CultureInfo.InvariantCulture);
                }
                this._ValuesText = string.Join(", ", values);
            }
        }

        public int Ordinal { get; private set; }
        public Oak2SerialPartKind Kind { get; private set; }

        public string SlotLabel
        {
            get { return "Part " + (this.Ordinal + 1); }
        }

        public string KindText
        {
            get
            {
                switch (this.Kind)
                {
                    case Oak2SerialPartKind.Integer: return "Carries A Value";
                    case Oak2SerialPartKind.List: return "Carries A Value List";
                    default: return "Plain Part";
                }
            }
        }

        public bool HasValue
        {
            get { return this.Kind == Oak2SerialPartKind.Integer; }
        }

        public bool HasValues
        {
            get { return this.Kind == Oak2SerialPartKind.List; }
        }

        public int PartId
        {
            get { return this._PartId; }
            set
            {
                if (this._PartId != value)
                {
                    var previous = this._PartId;
                    this._PartId = value;
                    this.NotifyOfPropertyChange(nameof(PartId));
                    if (this._Owner.ApplyPartId(this.Ordinal, value) == false)
                    {
                        this._PartId = previous;
                        this.NotifyOfPropertyChange(nameof(PartId));
                    }
                }
            }
        }

        public int Value
        {
            get { return this._Value; }
            set
            {
                if (this._Value != value)
                {
                    var previous = this._Value;
                    this._Value = value;
                    this.NotifyOfPropertyChange(nameof(Value));
                    if (this._Owner.ApplyPartValue(this.Ordinal, value) == false)
                    {
                        this._Value = previous;
                        this.NotifyOfPropertyChange(nameof(Value));
                    }
                }
            }
        }

        // Comma-separated list values, same count as stored:
        // each changed entry goes through the gate on its
        // own, so a bad entry refuses without touching the
        // rest.
        public string ValuesText
        {
            get { return this._ValuesText; }
            set
            {
                var trimmed = (value ?? string.Empty).Trim();
                if (this._ValuesText != trimmed)
                {
                    var previous = this._ValuesText;
                    this._ValuesText = trimmed;
                    this.NotifyOfPropertyChange(nameof(ValuesText));
                    if (this._Owner.ApplyPartValues(this.Ordinal, trimmed) == false)
                    {
                        this._ValuesText = previous;
                        this.NotifyOfPropertyChange(nameof(ValuesText));
                    }
                }
            }
        }
    }

    internal sealed class Bl4ItemEditorViewModel : TjPropertyChangedBase
    {
        private Bl4SerialRow _Row;
        private Oak2Item _Item;
        private string _Title = "Select An Item Above To Edit Its Level And Parts.";
        private string _DetailText = string.Empty;
        private string _StatusText = string.Empty;
        private int _Level;
        private int _NewPartId = 1;
        private string _StackCountText = "1";
        private bool _Loading;

        public ObservableCollection<Bl4PartRow> PartRows { get; } =
            new ObservableCollection<Bl4PartRow>();

        public WeaponCardModel WeaponCard { get; } = new WeaponCardModel();

        public bool ShowWeaponCard
        {
            get { return SettingsViewModel.CurrentShowWeaponCard; }
        }

        private void RefreshWeaponCard()
        {
            this.WeaponCard.GameKey = "bl4";
            if (this._Item == null)
            {
                this.WeaponCard.Clear("Weapon Card", "Borderlands 4",
                    "Select an item to see its parts. Plain part names and exact " +
                    "card numbers wait for Borderlands 4 game data from contributors.");
                return;
            }

            this.WeaponCard.Clear(this.Title, "Borderlands 4 · Level " + this._Level,
                "What each part adds cannot be named yet: Borderlands 4 part data " +
                "has not been donated, so nothing here is invented. Stacked copies " +
                "are counted, and stacking a part stacks whatever it adds.");
            this.WeaponCard.Add("Item Level", this._Level.ToString(),
                "Higher level scales the item's damage and stats.");
            var counts = new System.Collections.Generic.Dictionary<int, int>();
            foreach (var row in this.PartRows)
            {
                counts[row.PartId] = counts.ContainsKey(row.PartId) == true
                    ? counts[row.PartId] + 1 : 1;
            }

            foreach (var pair in counts)
            {
                this.WeaponCard.Add("Part Id " + pair.Key,
                    pair.Value > 1 ? "x" + pair.Value : "1",
                    pair.Value > 1
                        ? "Stacked " + pair.Value + " times, so its effect stacks " +
                          pair.Value + " times."
                        : "Adds this part's effect once game data names it.");
            }
        }

        public string Title
        {
            get { return this._Title; }
            private set
            {
                if (this._Title != value)
                {
                    this._Title = value;
                    this.NotifyOfPropertyChange(nameof(Title));
                }
            }
        }

        public string DetailText
        {
            get { return this._DetailText; }
            private set
            {
                if (this._DetailText != value)
                {
                    this._DetailText = value;
                    this.NotifyOfPropertyChange(nameof(DetailText));
                }
            }
        }

        public string StatusText
        {
            get { return this._StatusText; }
            private set
            {
                if (this._StatusText != value)
                {
                    this._StatusText = value;
                    this.NotifyOfPropertyChange(nameof(StatusText));
                }
            }
        }

        public bool HasItem
        {
            get { return this._Item != null; }
        }

        public bool HasHeader
        {
            get { return this._Item != null && this._Item.HasHeader; }
        }

        public int Level
        {
            get { return this._Level; }
            set
            {
                if (this._Level != value)
                {
                    var previous = this._Level;
                    this._Level = value;
                    this.NotifyOfPropertyChange(nameof(Level));
                    if (this._Loading == false &&
                        this.ApplyLevel(value) == false)
                    {
                        this._Level = previous;
                        this.NotifyOfPropertyChange(nameof(Level));
                    }
                }
            }
        }

        public int NewPartId
        {
            get { return this._NewPartId; }
            set
            {
                if (this._NewPartId != value)
                {
                    this._NewPartId = value;
                    this.NotifyOfPropertyChange(nameof(NewPartId));
                }
            }
        }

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

        public void SetRow(Bl4SerialRow row)
        {
            this._Row = row;
            this.Reload();
        }

        public void Clear()
        {
            this._Row = null;
            this._Item = null;
            this.PartRows.Clear();
            this.Title = "Select An Item Above To Edit Its Level And Parts.";
            this.DetailText = string.Empty;
            this.StatusText = string.Empty;
            this.NotifyOfPropertyChange(nameof(HasItem));
            this.NotifyOfPropertyChange(nameof(HasHeader));
            this.RefreshWeaponCard();
        }

        private void Reload()
        {
            this._Loading = true;
            try
            {
                this.PartRows.Clear();
                this._Item = null;
                if (this._Row == null)
                {
                    this.Title = "Select An Item Above To Edit Its Level And Parts.";
                    this.DetailText = string.Empty;
                    return;
                }
                Oak2Item item;
                string error;
                if (Oak2Item.TryParse(this._Row.Serial, out item, out error) == false)
                {
                    this.Title = this._Row.SlotText + " — This Serial Does Not Decode, So It Is Preserved Exactly As Stored.";
                    this.DetailText = error;
                    return;
                }
                this._Item = item;
                this.Title = this._Row.SlotText + " — " + item.SummaryText;
                this.DetailText =
                    "Part names, manufacturer and rarity live in Borderlands 4 game data I do not have yet — I do not own the game — so parts are labelled Part 1, Part 2 and so on with their stored ids, never invented names. " +
                    "Every edit has to round-trip through my serial codec before it sticks; a refused edit changes nothing. " +
                    "Hybrid stacking: add and duplicate parts freely, duplicates included — stack barrels on barrels. The editor sets no limit of its own; the game decides what it accepts and may ignore, drop or crash on a stack it cannot handle. " +
                    "Whether the game accepts a part it did not roll is an in-game question this panel cannot prove.";
                this._Level = item.HasHeader ? (int)item.Level : 0;
                this.NotifyOfPropertyChange(nameof(Level));
                for (int i = 0; i < item.Parts.Count; i++)
                {
                    this.PartRows.Add(new Bl4PartRow(this, i, item.Parts[i]));
                }
            }
            finally
            {
                this._Loading = false;
                this.NotifyOfPropertyChange(nameof(HasItem));
                this.NotifyOfPropertyChange(nameof(HasHeader));
                this.RefreshWeaponCard();
            }
        }

        // One gated edit: on success the row serial becomes
        // the proven new serial and the panel reloads from
        // it; on refusal the serial stands and the reason
        // shows plainly.
        private bool Apply(string serial, string error, string doneText)
        {
            if (serial == null)
            {
                this.StatusText = error;
                return false;
            }
            this._Row.Serial = serial;
            this.StatusText = doneText;
            this.Reload();
            return true;
        }

        private bool ApplyLevel(int level)
        {
            if (this._Item == null)
            {
                return false;
            }
            string serial, error;
            this._Item.TrySetLevel(level, out serial, out error);
            return this.Apply(serial, error,
                "Level set to " + level + " and proven by serial round-trip. Save to write it.");
        }

        internal bool ApplyPartId(int ordinal, int partId)
        {
            if (this._Item == null || this._Loading)
            {
                return false;
            }
            string serial, error;
            this._Item.TryReplacePart(ordinal, partId, out serial, out error);
            return this.Apply(serial, error,
                "Part " + (ordinal + 1) + " is now part id " + partId +
                ", proven by serial round-trip. Save to write it.");
        }

        internal bool ApplyPartValue(int ordinal, int value)
        {
            if (this._Item == null || this._Loading)
            {
                return false;
            }
            string serial, error;
            this._Item.TrySetPartValue(ordinal, value, out serial, out error);
            return this.Apply(serial, error,
                "Part " + (ordinal + 1) + " value set to " + value +
                ", proven by serial round-trip. Save to write it.");
        }

        internal bool ApplyPartValues(int ordinal, string text)
        {
            if (this._Item == null || this._Loading ||
                ordinal < 0 || ordinal >= this._Item.Parts.Count ||
                this._Item.Parts[ordinal].Values == null)
            {
                return false;
            }
            var entries = text.Split(',');
            if (entries.Length != this._Item.Parts[ordinal].Values.Count)
            {
                this.StatusText =
                    "That part carries " + this._Item.Parts[ordinal].Values.Count +
                    " values; keep the same count, comma-separated. Nothing was changed.";
                return false;
            }
            // Apply entry by entry against the freshest item
            // so each value passes the gate on its own.
            for (int i = 0; i < entries.Length; i++)
            {
                long value;
                if (long.TryParse(entries[i].Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out value) == false)
                {
                    this.StatusText = "\"" + entries[i].Trim() +
                        "\" is not a whole number, so nothing was changed.";
                    this.Reload();
                    return false;
                }
                if (value == this._Item.Parts[ordinal].Values[i].Value)
                {
                    continue;
                }
                string serial, error;
                if (this._Item.TrySetPartListValue(ordinal, i, value, out serial, out error) == false)
                {
                    this.StatusText = error;
                    this.Reload();
                    return false;
                }
                this._Row.Serial = serial;
                Oak2Item reparsed;
                string parseError;
                if (Oak2Item.TryParse(serial, out reparsed, out parseError) == false)
                {
                    this.StatusText = parseError;
                    this.Reload();
                    return false;
                }
                this._Item = reparsed;
            }
            this.StatusText = "Part " + (ordinal + 1) +
                " values updated, proven by serial round-trip. Save to write it.";
            this.Reload();
            return true;
        }

        public void AddPart()
        {
            if (this._Item == null)
            {
                return;
            }
            string serial, error;
            long count = this.StackCount;
            this._Item.TryAddParts(this._NewPartId, count, out serial, out error);
            this.Apply(serial, error,
                "Added " + count + " copie(s) of plain part id " + this._NewPartId +
                ", proven by serial round-trip. The editor set no limit; whether the game keeps the stack is unproven until tested in game. Save to write it.");
        }

        public void DuplicatePart(Bl4PartRow row)
        {
            if (this._Item == null || row == null)
            {
                return;
            }
            string serial, error;
            long count = this.StackCount;
            this._Item.TryDuplicatePart(row.Ordinal, count, out serial, out error);
            this.Apply(serial, error,
                "Stacked " + count + " more copie(s) of Part " + (row.Ordinal + 1) +
                ", proven by serial round-trip. The editor set no limit; whether the game keeps the stack is unproven until tested in game. Save to write it.");
        }

        public void RemovePart(Bl4PartRow row)
        {
            if (this._Item == null || row == null)
            {
                return;
            }
            string serial, error;
            this._Item.TryRemovePart(row.Ordinal, out serial, out error);
            this.Apply(serial, error,
                "Removed Part " + (row.Ordinal + 1) +
                ", proven by serial round-trip. Save to write it.");
        }
    }
}
