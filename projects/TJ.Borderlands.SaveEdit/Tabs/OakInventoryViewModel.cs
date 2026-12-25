// Borderlands 3 / Wonderlands Inventory panel: the backpack
// items with plain names and real part editing (2026-12-20,
// OakItemEditorViewModel), the equipped slots, and the
// character SDU levels. Only items the user changed are
// rewritten on save; untouched gear keeps its exact bytes.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.Oak;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class OakEquippedSlotRow
    {
        public string SlotName { get; set; }
        public string ItemText { get; set; }
    }

    internal sealed class OakSduRow : TjPropertyChangedBase
    {
        private int _Level;

        public string Path { get; set; }
        public string DisplayName { get; set; }
        public string StockMaxText { get; set; }

        public int Level
        {
            get { return this._Level; }
            set
            {
                var clamped = value < 0 ? 0 : value;
                if (this._Level != clamped)
                {
                    this._Level = clamped;
                    this.NotifyOfPropertyChange(nameof(Level));
                }
            }
        }
    }

    [TjExport(typeof(OakInventoryViewModel))]
    internal class OakInventoryViewModel : TjPropertyChangedBase
    {
        private string _SummaryText = "No Save Open";
        private int _EquippedCount;
        private bool _IsWonderlands;
        private bool _HasSave;

        public ObservableCollection<OakEquippedSlotRow> EquippedSlots { get; } =
            new ObservableCollection<OakEquippedSlotRow>();

        public ObservableCollection<OakSduRow> SduRows { get; } =
            new ObservableCollection<OakSduRow>();

        public OakItemEditorViewModel ItemEditor { get; } =
            new OakItemEditorViewModel("Backpack Items");

        public OakInventoryViewModel()
        {
            this.ItemEditor.ItemsChanged += this.RefreshSummaryText;
        }

        private void RefreshSummaryText()
        {
            if (this._HasSave == false)
            {
                return;
            }

            this.SummaryText =
                this.ItemEditor.Items.Count + " Item(s) In The Backpack · " +
                this._EquippedCount + " Equipped · Pick An Item Below To Edit " +
                "Its Level, Parts And " +
                (this._IsWonderlands == true
                    ? "Enchantment And Chaos Tier."
                    : "Anointment And Mayhem Level.");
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

        public void ImportData(OakSaveFile save)
        {
            var equippedByIndex = new Dictionary<int, string>();
            foreach (var slot in save.EquippedSlots)
            {
                if (slot.Enabled == true && slot.InventoryIndex >= 0)
                {
                    var name = OakData.SlotDisplayName(slot.SlotPath);
                    if (save.Game == OakGame.Wonderlands && name == "Shield")
                    {
                        name = "Ward";
                    }

                    equippedByIndex[slot.InventoryIndex] = name;
                }
            }

            this.ItemEditor.ImportData(
                save,
                new List<OakItemLocation> { OakItemLocation.Backpack },
                equippedByIndex);

            this.EquippedSlots.Clear();
            int equipped = 0;
            foreach (var slot in save.EquippedSlots)
            {
                string itemText;
                if (slot.Enabled == false)
                {
                    itemText = "Slot Not Unlocked Yet";
                }
                else if (slot.InventoryIndex < 0)
                {
                    itemText = "Empty";
                }
                else
                {
                    itemText = slot.InventoryIndex < this.ItemEditor.Items.Count
                        ? this.ItemEditor.Items[slot.InventoryIndex].DisplayName
                        : "Item " + (slot.InventoryIndex + 1) +
                          " In The Backpack";
                    equipped++;
                }

                var slotName = OakData.SlotDisplayName(slot.SlotPath);
                if (save.Game == OakGame.Wonderlands && slotName == "Shield")
                {
                    slotName = "Ward";
                }

                this.EquippedSlots.Add(new OakEquippedSlotRow
                {
                    SlotName = slotName,
                    ItemText = itemText,
                });
            }

            this.SduRows.Clear();
            foreach (var sdu in save.SduList)
            {
                int stockMax = OakData.SduStockMaxLevel(
                    save.Game == OakGame.Wonderlands
                        ? TJ.Borderlands.GameInfo.GameKind.Wonderlands
                        : TJ.Borderlands.GameInfo.GameKind.Borderlands3,
                    sdu.Path);
                this.SduRows.Add(new OakSduRow
                {
                    Path = sdu.Path,
                    DisplayName = OakData.SduDisplayName(sdu.Path),
                    Level = sdu.Level,
                    StockMaxText = stockMax > 0
                        ? "Stock Max " + stockMax
                        : string.Empty,
                });
            }

            this._EquippedCount = equipped;
            this._IsWonderlands = save.Game == OakGame.Wonderlands;
            this._HasSave = true;
            this.RefreshSummaryText();
        }

        public void ExportData(OakSaveFile save)
        {
            foreach (var row in this.SduRows)
            {
                save.SetSduLevel(row.Path, row.Level);
            }

            this.ItemEditor.ExportData(save);
        }

        public void ClearData()
        {
            this._HasSave = false;
            this.ItemEditor.ClearData();
            this.EquippedSlots.Clear();
            this.SduRows.Clear();
            this.SummaryText = "No Save Open";
        }
    }
}
