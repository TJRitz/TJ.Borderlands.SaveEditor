using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakInventoryView : UserControl
    {
        public OakInventoryView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as OakInventoryViewModel;
                if (model != null)
                {
                    SectionHost.Host(this.ItemEditorHost, model.ItemEditor);
                }
            };
        }
    }
}
