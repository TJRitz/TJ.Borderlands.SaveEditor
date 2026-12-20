using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4InventoryView : UserControl
    {
        public Bl4InventoryView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl4InventoryViewModel;
                if (model != null)
                {
                    SectionHost.Host(this.ItemEditorHost, model.ItemEditor);
                }
            };
        }
    }
}
