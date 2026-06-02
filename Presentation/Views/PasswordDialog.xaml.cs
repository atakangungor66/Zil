using System.Windows;

namespace SchoolBellSystem.Presentation.Views
{
    public partial class PasswordDialog : Window
    {
        public string Password => txtPassword.Password;

        public PasswordDialog()
        {
            InitializeComponent();
            txtPassword.Focus();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
