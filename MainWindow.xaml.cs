using Notification.Wpf;
using Notification.Wpf.Constants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace notification_lab
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        private readonly NotificationManager notificationManager;

        private NotificationHost stickNotifcationPanel;

        public MainWindow()
        {
            InitializeComponent();
            notificationManager = new NotificationManager();

            stickNotifcationPanel = new NotificationHost();
            stickNotifcationPanel.Show();

            ClipboardHelper ch = new ClipboardHelper(notificationManager);
            Thread clipboardThread = new Thread(new ThreadStart(ch.run));
            clipboardThread.Start();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
             notificationManager.Show(
                new NotificationContent
                {
                    Title = "test",
                    Message = "test",
                    Type = NotificationType.Information,
                },
                areaName: "DesktopArea",
                expirationTime: TimeSpan.FromSeconds(2)
            );
        }
    }
}