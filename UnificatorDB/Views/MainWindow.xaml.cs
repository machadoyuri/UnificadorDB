using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using UnificatorDB.Models;
using UnificatorDB.Services;

namespace UnificatorDB.Views
{
    public partial class MainWindow : Window
    {
        private SqlConnection _conn;
        private List<TableComparisonDisplay> _resultadosComparacao = new();
        private ICollectionView? _viewResultados;

        public MainWindow(SqlConnection conn)
        {
            InitializeComponent();
            _conn = conn;

            CarregarBancos();

            txtStatus.Visibility = Visibility.Collapsed;
            progressUnificacao.Visibility = Visibility.Collapsed;

            cmbFiltroTabela.ItemsSource = new List<string> { "Todas" };
            cmbFiltroTabela.SelectedIndex = 0;
        }

        private void CarregarBancos()
        {
            List<DatabaseInfo> bancos = SqlConnectionService.ListarBancos(_conn);
            listaBancos.ItemsSource = bancos;
        }
        private void AtualizarOrdemBancosSelecionados()
        {
            if (listaBancos.ItemsSource is not List<DatabaseInfo> bancos)
                return;

            foreach (var banco in bancos)
            {
                banco.OrdemSelecionada = "";
            }

            int ordem = 1;

            foreach (var item in listaBancos.SelectedItems)
            {
                if (item is DatabaseInfo banco)
                {
                    banco.OrdemSelecionada = $"Banco {ordem} selecionado";
                    ordem++;
                }
            }

            listaBancos.Items.Refresh();
        }
        private void listaBancos_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            AtualizarOrdemBancosSelecionados();
        }
        private void AtualizarProgresso(double valor, string mensagem)
        {
            progressUnificacao.Value = valor;
            txtStatus.Text = mensagem;
            Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
        }

        private void Comparar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                List<string> bancosSelecionados = new List<string>();

                foreach (var item in listaBancos.SelectedItems)
                {
                    if (item is DatabaseInfo banco)
                    {
                        bancosSelecionados.Add(banco.Name);
                    }
                }

                if (bancosSelecionados.Count < 2)
                {
                    MessageBox.Show("Selecione pelo menos 2 bancos para comparar.");
                    return;
                }

                List<TableComparisonResult> resultados =
                    SqlConnectionService.CompararTotaisTabelas(_conn, bancosSelecionados);

                List<TableComparisonDisplay> exibicao = new List<TableComparisonDisplay>();

                foreach (var resultado in resultados)
                {
                    TableComparisonDisplay item = new TableComparisonDisplay
                    {
                        Tabela = resultado.TableName,
                        Total = resultado.Total
                    };

                    if (bancosSelecionados.Count > 0 && resultado.CountsByDatabase.ContainsKey(bancosSelecionados[0]))
                        item.Banco1 = resultado.CountsByDatabase[bancosSelecionados[0]];

                    if (bancosSelecionados.Count > 1 && resultado.CountsByDatabase.ContainsKey(bancosSelecionados[1]))
                        item.Banco2 = resultado.CountsByDatabase[bancosSelecionados[1]];

                    if (bancosSelecionados.Count > 2 && resultado.CountsByDatabase.ContainsKey(bancosSelecionados[2]))
                        item.Banco3 = resultado.CountsByDatabase[bancosSelecionados[2]];

                    if (bancosSelecionados.Count > 3 && resultado.CountsByDatabase.ContainsKey(bancosSelecionados[3]))
                        item.Banco4 = resultado.CountsByDatabase[bancosSelecionados[3]];

                    if (bancosSelecionados.Count > 4 && resultado.CountsByDatabase.ContainsKey(bancosSelecionados[4]))
                        item.Banco5 = resultado.CountsByDatabase[bancosSelecionados[4]];

                    exibicao.Add(item);
                }

                _resultadosComparacao = exibicao;
                _viewResultados = CollectionViewSource.GetDefaultView(_resultadosComparacao);
                _viewResultados.Filter = FiltrarTabela;

                gridResultados.ItemsSource = _viewResultados;

                CarregarFiltroDeTabelas();
                AplicarFiltros();

                MessageBox.Show($"Foram comparadas {resultados.Count} tabelas em comum.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao comparar tabelas: " + ex.Message);
            }
        }

        private bool FiltrarTabela(object obj)
        {
            if (obj is not TableComparisonDisplay item)
                return false;

            string pesquisa = txtPesquisaTabela.Text?.Trim() ?? string.Empty;
            string filtroCombo = cmbFiltroTabela.SelectedItem?.ToString() ?? "Todas";

            bool atendePesquisa = string.IsNullOrWhiteSpace(pesquisa)
                || item.Tabela.Contains(pesquisa, StringComparison.OrdinalIgnoreCase);

            bool atendeCombo = filtroCombo == "Todas"
                || item.Tabela.Equals(filtroCombo, StringComparison.OrdinalIgnoreCase);

            return atendePesquisa && atendeCombo;
        }

        private void CarregarFiltroDeTabelas()
        {
            var tabelas = _resultadosComparacao
                .Select(x => x.Tabela)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            tabelas.Insert(0, "Todas");

            cmbFiltroTabela.ItemsSource = tabelas;
            cmbFiltroTabela.SelectedIndex = 0;
        }

        private void AplicarFiltros()
        {
            _viewResultados?.Refresh();
        }

        private void FiltroTabela_Changed(object sender, RoutedEventArgs e)
        {
            AplicarFiltros();
        }

        private void LimparFiltros_Click(object sender, RoutedEventArgs e)
        {
            txtPesquisaTabela.Text = string.Empty;
            cmbFiltroTabela.SelectedIndex = 0;
            AplicarFiltros();
        }

        private void Unificar_Click(object sender, RoutedEventArgs e)
        {
            string bancoDestino = txtBancoDestino.Text.Trim();

            if (string.IsNullOrWhiteSpace(bancoDestino))
            {
                MessageBox.Show("Informe o nome do banco unificado.");
                return;
            }

            if (!Regex.IsMatch(bancoDestino, @"^[a-zA-Z0-9_]+$"))
            {
                MessageBox.Show("Nome do banco inválido. Use apenas letras, números e underscore.");
                return;
            }

            try
            {
                List<string> bancosSelecionados = new List<string>();

                foreach (var item in listaBancos.SelectedItems)
                {
                    if (item is DatabaseInfo banco)
                        bancosSelecionados.Add(banco.Name);
                }

                if (bancosSelecionados.Count < 2)
                {
                    MessageBox.Show("Selecione pelo menos dois bancos.");
                    return;
                }

                btnUnificar.IsEnabled = false;
                btnComparar.IsEnabled = false;

                txtStatus.Visibility = Visibility.Visible;
                progressUnificacao.Visibility = Visibility.Visible;
                progressUnificacao.Value = 0;

                AtualizarProgresso(5, "Criando banco de destino...");
                SqlConnectionService.CriarBanco(_conn, bancoDestino);

                List<string> tabelas =
                    SqlConnectionService.CompararTabelasEmComum(_conn, bancosSelecionados);

                // EMPRESAS PRIMEIRO
                if (tabelas.Contains("empresas"))
                {
                    AtualizarProgresso(8, "Preparando tabela empresas...");
                    SqlConnectionService.CriarTabelaDestino(_conn, bancosSelecionados[0], bancoDestino, "empresas");
                    SqlConnectionService.CriarTabelaMapaEmpresas(_conn, bancoDestino);

                    foreach (string banco in bancosSelecionados)
                    {
                        AtualizarProgresso(9, $"Unificando empresas do banco {banco}...");
                        SqlConnectionService.CopiarEmpresasComNovoId(_conn, banco, bancoDestino);
                    }
                }

                int totalEtapas = tabelas.Count;
                int etapaAtual = 0;

                foreach (string tabela in tabelas)
                {
                    etapaAtual++;

                    // empresas já foi tratada antes
                    if (tabela.Equals("empresas", StringComparison.OrdinalIgnoreCase))
                        continue;

                    double progressoBase = 10 + ((double)(etapaAtual - 1) / totalEtapas) * 75;
                    AtualizarProgresso(progressoBase, $"Criando estrutura da tabela {tabela}...");

                    SqlConnectionService.CriarTabelaDestino(_conn, bancosSelecionados[0], bancoDestino, tabela);

                    foreach (string banco in bancosSelecionados)
                    {
                        AtualizarProgresso(progressoBase, $"Unificando tabela {tabela} do banco {banco}...");

                        if (tabela.Equals("funcionarios", StringComparison.OrdinalIgnoreCase))
                        {
                            SqlConnectionService.CopiarFuncionariosComRegraCpf(_conn, banco, bancoDestino);
                        }
                        else
                        {
                            SqlConnectionService.CopiarDados(_conn, banco, bancoDestino, tabela);
                        }
                    }

                    double progressoTabela = 10 + ((double)etapaAtual / totalEtapas) * 75;
                    AtualizarProgresso(progressoTabela, $"Tabela {tabela} concluída.");
                }

                AtualizarProgresso(90, "Corrigindo tabela de logs...");
                SqlConnectionService.CorrigirTabelaLogs(_conn, bancoDestino);

                AtualizarProgresso(95, "Validando banco unificado...");
                List<ValidationResult> validacao =
                    SqlConnectionService.ValidarBancoUnificado(_conn, bancosSelecionados, bancoDestino);

                AtualizarProgresso(100, "Unificação concluída com sucesso.");

                ValidationWindow telaValidacao = new ValidationWindow(validacao);
                telaValidacao.Show();

                MessageBox.Show("Unificação concluída com sucesso!");
            }
            catch (Exception ex)
            {
                txtStatus.Visibility = Visibility.Visible;
                progressUnificacao.Visibility = Visibility.Visible;
                AtualizarProgresso(0, "Erro na unificação.");
                MessageBox.Show("Erro na unificação: " + ex.Message);
            }
            finally
            {
                btnUnificar.IsEnabled = true;
                btnComparar.IsEnabled = true;
            }
        }
    }
}