using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace TODO
{
    /// <summary>
    /// Логика взаимодействия для AdminPanel.xaml
    /// </summary>
    public partial class AdminPanel : Window
    {
        private readonly MySqlConnection connect;
        private string UserStatus;
        public AdminPanel(MySqlConnection connect, string UserStatus)
        {
            this.UserStatus = UserStatus;
            this.connect = connect;
            InitializeComponent();
            Loadtd();
        }

        private void Loadtd()
        {
            UsersGrid.ItemsSource = null;
            string query = "SELECT * FROM users WHERE UserStatus = \"User\"";
            if (UserStatus == "SuperAdmin")
            {
                UserStatusPanel.Visibility = Visibility.Visible;
                query = "SELECT * FROM users ";
                //WHERE UserStatus = \"Admin\"
            }

            using (var cmd = new MySqlCommand(query, connect))
            {
                using var adapter = new MySqlDataAdapter(cmd);
                DataTable table = new DataTable();
                adapter.Fill(table);

                UsersGrid.ItemsSource = table.DefaultView;

                //using (var reader = cmd.ExecuteReader())
                //{
                //    while (reader.Read())
                //    {

                //        LoginInput.Text = reader.GetString("UserName");
                //        PasswordInput.Text = reader.GetString("PasswordHash");
                //        StatusInput.Text = reader.GetString("UserStatus");
                //    }
                //}
            }
        }


        private void UsersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {


            if (UsersGrid.SelectedItem is DataRowView rowView)
            {


                LoginInput.Text = rowView[1].ToString();
                PasswordInput.Text = rowView[2].ToString();
                StatusInput.Text = rowView[3].ToString();
            }
            //var row = UsersGrid.row;
        }



        private void Button_Click(object sender, RoutedEventArgs e)
        {
            string login = LoginInput.Text.Trim();
            string password = PasswordInput.Text.Trim();
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            password = $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Заполните и заголовок, и текст заметки!");
                return;
            }


            string query = @"INSERT INTO users (UserName, PasswordHash, UserStatus) 
                                 VALUES (@UserName, @PasswordHash, @UserStatus)";

            using (var cmd = new MySqlCommand(query, connect))
            {
                cmd.Parameters.AddWithValue("@UserName", login);
                cmd.Parameters.AddWithValue("@PasswordHash", password);
                cmd.Parameters.AddWithValue("@UserStatus", StatusInput.Text.Trim());
                cmd.ExecuteNonQuery();
            }
            Loadtd();

        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            string login = LoginInput.Text.Trim();
            string password = PasswordInput.Text.Trim();
            if (password.Length<15)
            {
                byte[] salt = RandomNumberGenerator.GetBytes(16);
                byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
                password = $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}"; 
            }

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Заполните и логин, и пароль пользователся!");
                return;
            }
            string sql = $"UPDATE users SET PasswordHash = \"{password}\",UserStatus = \"{StatusInput.Text.Trim()}\" where UserName = \"{login}\";";
            using var command = new MySqlCommand(sql, connect);
            command.ExecuteNonQuery();
            Loadtd();
        }

        private void Button_Click_2(object sender, RoutedEventArgs e)
        {
            string login = LoginInput.Text.Trim();
            string password = PasswordInput.Text.Trim();
            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Заполните и логин, и пароль пользователся!");
                return;
            }
            string sql = $"DELETE from users where UserName = \"{login}\";";
            using var command = new MySqlCommand(sql, connect);
            command.ExecuteNonQuery();
            Loadtd();
        }
    }
}
