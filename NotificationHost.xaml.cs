using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace notification_lab
{
    /// <summary>
    /// Interaction logic for NotificationHost.xaml
    /// </summary>
    public partial class NotificationHost : Window
    {
        public NotificationHost()
        {
            InitializeComponent();

            // default set to desktop left bottom
            var wa = SystemParameters.WorkArea;
            this.Left = wa.Left + 0;
            this.Top = wa.Bottom - this.Height - 0;
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}
