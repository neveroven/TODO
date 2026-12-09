using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;

namespace TODO
{
    public class Conn
    {
        public Conn(){
            openconn();
        }
        public string connstr = "server=127.0.0.1;uid=root;pwd=root;database=todo";
        public MySqlConnection conn = new();
        
        public void openconn()
        {
            try
            {
                conn.ConnectionString = connstr;
                conn.Open();
            }
            catch (MySql.Data.MySqlClient.MySqlException ex)
            {
                MessageBox.Show(ex.Message);
            }

        }
        
    }
}
