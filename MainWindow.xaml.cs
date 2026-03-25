using System;
using Microsoft.Data.SqlClient;
using System.Windows;

namespace ShoeStore
{
    public partial class MainWindow : Window
    {
        private string connectionString = @"Server=localhost\SQLEXPRESS;Database=ShoeStoreDB;Trusted_Connection=True;TrustServerCertificate=True;";

        public MainWindow()
        {
            InitializeComponent();
            // Тот код импорта, что мы писали раньше, здесь больше не нужен. Удаляем его.
        }

        private void ButtonLogin_Click(object sender, RoutedEventArgs e)
        {
            string login = TextBoxLogin.Text;
            string password = PasswordBoxPass.Password;

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Пожалуйста, заполните все поля!");
                return;
            }

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    // Ищем пользователя и его роль
                    string sql = @"SELECT UserSurname, UserName, UserPatronymic, RoleName 
                                   FROM [User] 
                                   JOIN [Role] ON [User].UserRole = [Role].RoleID 
                                   WHERE UserLogin = @login AND UserPassword = @pass";

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@login", login);
                        cmd.Parameters.AddWithValue("@pass", password);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                string fullName = $"{reader["UserSurname"]} {reader["UserName"]} {reader["UserPatronymic"]}";
                                string role = reader["RoleName"].ToString();

                                ProductsWindow productsWin = new ProductsWindow(fullName, role);
                                productsWin.Show();
                                this.Close(); // Закрываем окно логина
                            }
                            else
                            {
                                MessageBox.Show("Неверный логин или пароль!");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка подключения: " + ex.Message);
            }
        }

        private void ButtonGuest_Click(object sender, RoutedEventArgs e)
        {
            ProductsWindow productsWin = new ProductsWindow("Гость", "Гость");
            productsWin.Show();
            this.Close();
        }
    }
}