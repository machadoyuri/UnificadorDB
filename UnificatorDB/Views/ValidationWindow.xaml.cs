using System.Collections.Generic;
using System.Windows;
using UnificatorDB.Models;

namespace UnificatorDB.Views
{
    public partial class ValidationWindow : Window
    {
        public ValidationWindow(List<ValidationResult> resultados)
        {
            InitializeComponent();
            gridValidacao.ItemsSource = resultados;
        }
    }
}