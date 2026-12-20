using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakProfileView : UserControl
    {
        public OakProfileView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as OakProfileViewModel;
                if (model != null)
                {
                    SectionHost.Host(this.ItemEditorHost, model.ItemEditor);
                }
            };
        }
    }
}
