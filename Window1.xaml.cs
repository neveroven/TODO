using MySql.Data.MySqlClient;
using Org.BouncyCastle.Tls;
using System;
using System.Collections.Generic;
using System.Data;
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
    public class NoteItem
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Content { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public partial class Window1 : Window
    {
        private readonly MySqlConnection connect;
        private readonly int _currentUserId;
        private string UserStatus;

        public Window1(MySqlConnection connect, int currentUserId, string UserStatus)
        {
            InitializeComponent();
            this.connect = connect;
            _currentUserId = currentUserId;
            this.UserStatus = UserStatus;
            LoadNotes();
            if (UserStatus == "Admin"||UserStatus == "SuperAdmin") {
                bt2.Visibility = Visibility.Visible;
            }
        }

        private void LoadNotes()
        {
            var notes = new List<NoteItem>();

            string query = "SELECT Id, Title, Content, CreatedAt FROM notes WHERE UserId = @userId ORDER BY Id DESC";
            if (UserStatus !="User")
            {
                query = "SELECT Id, Title, Content, CreatedAt FROM notes ORDER BY Id DESC";
            }
            using (var cmd = new MySqlCommand(query, connect))
            {
                if (UserStatus == "User")
                {
                    cmd.Parameters.AddWithValue("@userId", _currentUserId);
                }
                    using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        notes.Add(new NoteItem
                        {
                            Id = reader.GetInt32("Id"),
                            Title = reader.GetString("Title"),
                            Content = reader.GetString("Content"),
                            CreatedAt = reader.GetDateTime("CreatedAt")
                        });
                    }
                }
            }
            NotesGrid.ItemsSource = notes;


        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            string title = TitleInput.Text.Trim();
            string content = ContentInput.Text.Trim();

            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(content))
            {
                MessageBox.Show("Заполните и заголовок, и текст заметки!");
                return;
            }


            string query = @"INSERT INTO notes (Title, Content, UserId, CreatedAt) 
                                 VALUES (@title, @content, @userId, @createdAt)";

            using (var cmd = new MySqlCommand(query, connect))
            {
                cmd.Parameters.AddWithValue("@title", title);
                cmd.Parameters.AddWithValue("@content", content);
                cmd.Parameters.AddWithValue("@userId", _currentUserId);
                cmd.Parameters.AddWithValue("@createdAt", DateTime.Now.Date);
                cmd.ExecuteNonQuery();
            }

            TitleInput.Clear();
            ContentInput.Clear();
            LoadNotes();

        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            if (NotesGrid.SelectedItem is NoteItem selectedNote)
            {

                string query = "DELETE FROM notes WHERE Id = @id AND UserId = @userId";
                using (var cmd = new MySqlCommand(query, connect))
                {
                    cmd.Parameters.AddWithValue("@id", selectedNote.Id);
                    cmd.Parameters.AddWithValue("@userId", _currentUserId);
                    cmd.ExecuteNonQuery();
                }

                LoadNotes();
            }
            else
            {
                MessageBox.Show("Выберите заметку в таблице для удаления!");
            }
        }

        private void Button_Click_2(object sender, RoutedEventArgs e)
        {
            AdminPanel adminPanel = new(connect,UserStatus);
            adminPanel.Show();
        }
    }
}