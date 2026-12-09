using MySql.Data.MySqlClient;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using static TODO.Conn;

namespace TODO
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        MySqlConnection connect;
        public MainWindow()
        {
            Conn conn = new();
            connect = conn.conn;
            InitializeComponent();
        }
        public static bool VerifyPassword(string password, string storedHash)
        {
            var parts = storedHash.Split('.');
            if (parts.Length != 2) return false;

            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expectedHash = Convert.FromBase64String(parts[1]);
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            string login = loginTextBox.Text;
            string password = passwordTextBox.Text;
            string sql = $"SELECT PasswordHash, Id, UserStatus FROM `ToDo`.`users` where username = \"{login}\";";
            using var command = new MySqlCommand(sql, connect);
            using var reader = command.ExecuteReader();
            reader.Read();
            int user_id = reader.GetInt16("Id");
            string UserStatus = reader.GetString("UserStatus");
            if (VerifyPassword(password, reader.GetString("PasswordHash")))
            {
                //создание токена но мне лень
                MessageBox.Show("Вы авторизированны");
                reader.Close();
                Window1 window1 = new(connect, user_id, UserStatus);
                window1.Show();
                this.Close();
            }

        }
    }
}