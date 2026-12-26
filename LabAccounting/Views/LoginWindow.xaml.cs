using System.Windows;
using LabAccounting.Models;
using LabAccounting.Services;
using Microsoft.Data.SqlClient;

namespace LabAccounting.Views;

public partial class LoginWindow : Window
{
    public LoginWindow() => InitializeComponent();

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var user = AuthService.Login(LoginBox.Text, PasswordBox.Password);

            // Роль определяет, какое окно открывается: интерфейс адаптируется под права.
            Window next = user.Role switch
            {
                UserRole.Admin => new AdminWindow(),
                UserRole.Teacher => new TeacherWindow(),
                _ => new StudentWindow()
            };

            next.Show();
            Close();
        }
        catch (SqlException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка базы данных",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка входа",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
