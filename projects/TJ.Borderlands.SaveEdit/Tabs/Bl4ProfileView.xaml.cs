using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4ProfileView : UserControl
    {
        public Bl4ProfileView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl4ProfileViewModel;
                if (model != null)
                {
                    SectionHost.Host(this.ItemEditorHost, model.ItemEditor);
                }
            };
        }
    }
}
