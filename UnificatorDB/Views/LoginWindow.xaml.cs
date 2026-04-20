using System;
using System.Windows;
using Microsoft.Data.SqlClient;
using UnificatorDB.Services;

namespace UnificatorDB.Views
{
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
        }

        private void Conectar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string servidor = txtServidor.Text;
                string usuario = txtUsuario.Text;
                string senha = txtSenha.Password;

                SqlConnection conn =
                    SqlConnectionService.Conectar(servidor, usuario, senha);

                MainWindow main = new MainWindow(conn);
                main.Show();

                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao conectar: " + ex.Message);
            }
        }

        private void CheckBox_Checked(object sender, RoutedEventArgs e)
        {

        }
    }
}