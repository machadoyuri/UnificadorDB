using System;
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Linq;
using UnificatorDB.Models;

namespace UnificatorDB.Services
{
    public class SqlConnectionService
    {
        public static SqlConnection Conectar(string servidor, string usuario, string senha)
        {
            string connectionString = $"Server={servidor};Database=master;User Id={usuario};Password={senha};TrustServerCertificate=True";
            SqlConnection conn = new SqlConnection(connectionString);
            conn.Open();

            return conn;
        }

        public static List<DatabaseInfo> ListarBancos(SqlConnection conn)
        {
            List<DatabaseInfo> bancos = new List<DatabaseInfo>();
            string sql = @"
            SELECT name 
            FROM sys.databases
            WHERE database_id > 4";

            SqlCommand cmd = new SqlCommand(sql, conn);
            SqlDataReader reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                bancos.Add(new DatabaseInfo
                {
                    Name = reader["name"]?.ToString() ?? ""
                });
            }

            reader.Close();
            return bancos;
        }

        public static List<string> ListarTabelas(SqlConnection conn, string nomeBanco)
        {
            List<string> tabelas = new List<string>();

            string sql = $@"
        SELECT TABLE_NAME
        FROM [{nomeBanco}].INFORMATION_SCHEMA.TABLES
        WHERE TABLE_TYPE = 'BASE TABLE'
        ORDER BY TABLE_NAME";

            SqlCommand cmd = new SqlCommand(sql, conn);
            SqlDataReader reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                tabelas.Add(reader["TABLE_NAME"]?.ToString() ?? "");
            }

            reader.Close();

            return tabelas;
        }

        public static List<string> CompararTabelasEmComum(SqlConnection conn, List<string> bancosSelecionados)
        {
            List<string> tabelasComuns = new List<string>();

            if (bancosSelecionados == null || bancosSelecionados.Count < 2)
                return tabelasComuns;

            List<string> tabelasBase = ListarTabelas(conn, bancosSelecionados[0]);

            foreach (string tabela in tabelasBase)
            {
                bool existeEmTodos = true;

                for (int i = 1; i < bancosSelecionados.Count; i++)
                {
                    List<string> tabelasBanco = ListarTabelas(conn, bancosSelecionados[i]);

                    if (!tabelasBanco.Contains(tabela))
                    {
                        existeEmTodos = false;
                        break;
                    }
                }

                if (existeEmTodos)
                {
                    tabelasComuns.Add(tabela);
                }
            }

            return tabelasComuns;
        }

        public static int ContarRegistrosTabela(SqlConnection conn, string nomeBanco, string nomeTabela)
        {
            string sql = $"SELECT COUNT(*) FROM [{nomeBanco}].dbo.[{nomeTabela}]";

            SqlCommand cmd = new SqlCommand(sql, conn);
            object resultado = cmd.ExecuteScalar();

            return Convert.ToInt32(resultado);
        }

        public static List<TableComparisonResult> CompararTotaisTabelas(SqlConnection conn, List<string> bancosSelecionados)
        {
            List<TableComparisonResult> resultados = new List<TableComparisonResult>();

            List<string> tabelasComuns = CompararTabelasEmComum(conn, bancosSelecionados);

            foreach (string tabela in tabelasComuns)
            {
                TableComparisonResult item = new TableComparisonResult
                {
                    TableName = tabela
                };

                int total = 0;

                foreach (string banco in bancosSelecionados)
                {
                    int quantidade = ContarRegistrosTabela(conn, banco, tabela);
                    item.CountsByDatabase[banco] = quantidade;
                    total += quantidade;
                }

                item.Total = total;
                resultados.Add(item);
            }

            return resultados;
        }

        public static void CriarBanco(SqlConnection conn, string nomeBanco)
        {
            string sql = $@"IF DB_ID('{nomeBanco}') IS NULL CREATE DATABASE [{nomeBanco}]";
            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        public static void CriarTabelaDestino(SqlConnection conn, string bancoOrigem, string bancoDestino, string tabela)
        {
            string sql = $@"IF OBJECT_ID('{bancoDestino}.dbo.{tabela}') IS NULL
            SELECT * INTO [{bancoDestino}].dbo.[{tabela}]
            FROM [{bancoOrigem}].dbo.[{tabela}]
            WHERE 1 = 0";

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        public static void CopiarDados(SqlConnection conn, string bancoOrigem, string bancoDestino, string tabela)
        {
            List<string> colunas = ListarColunas(conn, bancoOrigem, tabela);

            if (colunas.Count == 0)
                return;

            string listaColunas = string.Join(", ", colunas.Select(c => $"[{c}]"));
            bool temIdentity = TabelaTemIdentity(conn, bancoDestino, tabela);

            string sql;

            if (temIdentity)
            {
                sql = $@"
            SET IDENTITY_INSERT [{bancoDestino}].dbo.[{tabela}] ON;

            INSERT INTO [{bancoDestino}].dbo.[{tabela}] ({listaColunas})
            SELECT {listaColunas}
            FROM [{bancoOrigem}].dbo.[{tabela}];

            SET IDENTITY_INSERT [{bancoDestino}].dbo.[{tabela}] OFF;";
            }
            else
            {
                sql = $@"
            INSERT INTO [{bancoDestino}].dbo.[{tabela}] ({listaColunas})
            SELECT {listaColunas}
            FROM [{bancoOrigem}].dbo.[{tabela}];";
            }

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        public static List<string> ListarColunas(SqlConnection conn, string nomeBanco, string nomeTabela)
        {
            List<string> colunas = new List<string>();

            string sql = $@"
            SELECT COLUMN_NAME
            FROM [{nomeBanco}].INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME = '{nomeTabela}'
            ORDER BY ORDINAL_POSITION";

            SqlCommand cmd = new SqlCommand(sql, conn);
            SqlDataReader reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                colunas.Add(reader["COLUMN_NAME"]?.ToString() ?? "");
            }

            reader.Close();
            return colunas;
        }

        public static List<string> ListarColunasExceto(SqlConnection conn, string nomeBanco, string nomeTabela, string colunaExcluir)
        {
            List<string> colunas = new List<string>();

            string sql = $@"
        SELECT COLUMN_NAME
        FROM [{nomeBanco}].INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_NAME = @Tabela
          AND COLUMN_NAME <> @ColunaExcluir
        ORDER BY ORDINAL_POSITION";

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Tabela", nomeTabela);
            cmd.Parameters.AddWithValue("@ColunaExcluir", colunaExcluir);

            SqlDataReader reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                colunas.Add(reader["COLUMN_NAME"]?.ToString() ?? "");
            }

            reader.Close();
            return colunas;
        }

        public static bool TabelaTemIdentity(SqlConnection conn, string nomeBanco, string nomeTabela)
        {
            string sql = $@"
        SELECT COUNT(*)
        FROM [{nomeBanco}].sys.columns c
        INNER JOIN [{nomeBanco}].sys.tables t ON c.object_id = t.object_id
        WHERE t.name = @Tabela
          AND c.is_identity = 1";

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Tabela", nomeTabela);

            int count = Convert.ToInt32(cmd.ExecuteScalar());
            return count > 0;
        }

        public static void CriarTabelaMapaEmpresas(SqlConnection conn, string bancoDestino)
        {
            string sql = $@"
    IF OBJECT_ID('{bancoDestino}.dbo.mapa_empresas_unificacao') IS NULL
    BEGIN
        CREATE TABLE [{bancoDestino}].dbo.mapa_empresas_unificacao
        (
            banco_origem NVARCHAR(200) NOT NULL,
            id_origem INT NOT NULL,
            id_destino INT NOT NULL
        );
    END";

            new SqlCommand(sql, conn).ExecuteNonQuery();
        }

        public static void CopiarEmpresasComNovoId(SqlConnection conn, string bancoOrigem, string bancoDestino)
        {
            List<string> colunasSemId = ListarColunasExceto(conn, bancoOrigem, "empresas", "id");

            if (colunasSemId.Count == 0)
                return;

            string colunasInsert = string.Join(", ", colunasSemId.Select(c => $"[{c}]"));
            string colunasSource = string.Join(", ", colunasSemId.Select(c => $"src.[{c}]"));

            string sql = $@"
    DECLARE @IdEmpresaPadraoDestino INT;

    -- procura se a empresa padrão já foi inserida antes
    SELECT TOP 1 @IdEmpresaPadraoDestino = id
    FROM [{bancoDestino}].dbo.[empresas]
    WHERE nome = 'Teste do Relógio';

    -- se ainda não existe, insere a empresa padrão do banco atual (id = 1)
    IF @IdEmpresaPadraoDestino IS NULL
    BEGIN
        DECLARE @MapaPadrao TABLE
        (
            id_origem INT,
            id_destino INT
        );

        MERGE [{bancoDestino}].dbo.[empresas] AS target
        USING
        (
            SELECT *
            FROM [{bancoOrigem}].dbo.[empresas]
            WHERE id = 1
              AND nome = 'Teste do Relógio'
        ) AS src
        ON 1 = 0
        WHEN NOT MATCHED THEN
            INSERT ({colunasInsert})
            VALUES ({colunasSource})
        OUTPUT
            src.id,
            INSERTED.id
        INTO @MapaPadrao(id_origem, id_destino);

        INSERT INTO [{bancoDestino}].dbo.[mapa_empresas_unificacao]
            (banco_origem, id_origem, id_destino)
        SELECT
            @BancoOrigem,
            id_origem,
            id_destino
        FROM @MapaPadrao;

        SELECT TOP 1 @IdEmpresaPadraoDestino = id_destino
        FROM @MapaPadrao;
    END
    ELSE
    BEGIN
        -- se já existe a empresa padrão, só cria o mapa do id=1 do banco atual para ela
        IF EXISTS (
            SELECT 1
            FROM [{bancoOrigem}].dbo.[empresas]
            WHERE id = 1
              AND nome = 'Teste do Relógio'
        )
        BEGIN
            INSERT INTO [{bancoDestino}].dbo.[mapa_empresas_unificacao]
                (banco_origem, id_origem, id_destino)
            SELECT
                @BancoOrigem,
                1,
                @IdEmpresaPadraoDestino
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM [{bancoDestino}].dbo.[mapa_empresas_unificacao]
                WHERE banco_origem = @BancoOrigem
                  AND id_origem = 1
            );
        END
    END

    -- agora insere as demais empresas normalmente, exceto a padrão id=1
    MERGE [{bancoDestino}].dbo.[empresas] AS target
    USING
    (
        SELECT *
        FROM [{bancoOrigem}].dbo.[empresas]
        WHERE NOT (id = 1 AND nome = 'Teste do Relógio')
    ) AS src
    ON 1 = 0
    WHEN NOT MATCHED THEN
        INSERT ({colunasInsert})
        VALUES ({colunasSource})
    OUTPUT
        @BancoOrigem,
        src.id,
        INSERTED.id
    INTO [{bancoDestino}].dbo.[mapa_empresas_unificacao]
        (banco_origem, id_origem, id_destino);";

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@BancoOrigem", bancoOrigem);
            cmd.ExecuteNonQuery();
        }

        public static List<ValidationResult> ValidarBancoUnificado(SqlConnection conn, List<string> bancosSelecionados, string bancoUnificado)
        {
            List<ValidationResult> resultados = new List<ValidationResult>();

            List<string> tabelasComuns = CompararTabelasEmComum(conn, bancosSelecionados);

            foreach (string tabela in tabelasComuns)
            {
                ValidationResult item = new ValidationResult
                {
                    Tabela = tabela
                };

                int totalEsperado = 0;

                if (bancosSelecionados.Count > 0)
                {
                    item.Banco1 = ContarRegistrosTabela(conn, bancosSelecionados[0], tabela);
                    totalEsperado += item.Banco1;
                }

                if (bancosSelecionados.Count > 1)
                {
                    item.Banco2 = ContarRegistrosTabela(conn, bancosSelecionados[1], tabela);
                    totalEsperado += item.Banco2;
                }

                if (bancosSelecionados.Count > 2)
                {
                    item.Banco3 = ContarRegistrosTabela(conn, bancosSelecionados[2], tabela);
                    totalEsperado += item.Banco3;
                }

                if (bancosSelecionados.Count > 3)
                {
                    item.Banco4 = ContarRegistrosTabela(conn, bancosSelecionados[3], tabela);
                    totalEsperado += item.Banco4;
                }

                if (bancosSelecionados.Count > 4)
                {
                    item.Banco5 = ContarRegistrosTabela(conn, bancosSelecionados[4], tabela);
                    totalEsperado += item.Banco5;
                }

                item.TotalEsperado = totalEsperado;
                item.BancoUnificado = ContarRegistrosTabela(conn, bancoUnificado, tabela);

                if (tabela.Equals("funcionarios", StringComparison.OrdinalIgnoreCase))
                {
                    item.Status = "Regra CPF aplicada";
                }
                else
                {
                    item.Status = item.BancoUnificado == item.TotalEsperado ? "OK" : "Divergente";
                }

                resultados.Add(item);
            }

            return resultados;
        }

        public static void CorrigirTabelaLogs(SqlConnection conn, string bancoDestino)
        {
            string sql = $@"
    IF EXISTS (
        SELECT 1
        FROM [{bancoDestino}].sys.tables
        WHERE name = 'logs'
    )
    BEGIN
        IF EXISTS (
            SELECT 1
            FROM [{bancoDestino}].sys.columns c
            INNER JOIN [{bancoDestino}].sys.tables t
                ON c.object_id = t.object_id
            WHERE t.name = 'logs'
              AND c.name = 'data_hora'
        )
        BEGIN
            UPDATE [{bancoDestino}].dbo.[logs]
            SET [data_hora] = GETDATE()
            WHERE [data_hora] IS NULL;

            IF NOT EXISTS (
                SELECT 1
                FROM [{bancoDestino}].sys.default_constraints dc
                INNER JOIN [{bancoDestino}].sys.columns c
                    ON dc.parent_object_id = c.object_id
                   AND dc.parent_column_id = c.column_id
                INNER JOIN [{bancoDestino}].sys.tables t
                    ON t.object_id = c.object_id
                WHERE t.name = 'logs'
                  AND c.name = 'data_hora'
            )
            BEGIN
                ALTER TABLE [{bancoDestino}].dbo.[logs]
                ADD CONSTRAINT [DF_logs_data_hora]
                DEFAULT GETDATE() FOR [data_hora];
            END
        END
    END
    ";

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        public static void CopiarFuncionariosComRegraCpf(SqlConnection conn, string bancoOrigem, string bancoDestino)
        {
            List<string> colunas = ListarColunas(conn, bancoOrigem, "funcionarios");

            if (colunas.Count == 0)
                return;

            string listaColunas = string.Join(", ", colunas.Select(c => $"[{c}]"));
            bool temIdentity = TabelaTemIdentity(conn, bancoDestino, "funcionarios");
            string dataMaximaSmallDateTime = "2079-06-06";

            string sql = string.Empty;

            if (temIdentity)
            {
                sql += $"SET IDENTITY_INSERT [{bancoDestino}].dbo.[funcionarios] ON; ";
            }

            sql += $@"
    INSERT INTO [{bancoDestino}].dbo.[funcionarios] ({listaColunas})
    SELECT {listaColunas}
    FROM [{bancoOrigem}].dbo.[funcionarios]
    WHERE cpf IS NULL
       OR LTRIM(RTRIM(cpf)) = '';";

            sql += $@"
    ;WITH Origem AS
    (
        SELECT *
        FROM [{bancoOrigem}].dbo.[funcionarios]
        WHERE cpf IS NOT NULL
          AND LTRIM(RTRIM(cpf)) <> ''
    )
    INSERT INTO [{bancoDestino}].dbo.[funcionarios] ({listaColunas})
    SELECT {listaColunas}
    FROM Origem o
    WHERE
        o.invisivel = 1
        OR
        NOT EXISTS
        (
            SELECT 1
            FROM [{bancoDestino}].dbo.[funcionarios] d
            WHERE d.cpf = o.cpf
              AND d.invisivel = 0
              AND o.invisivel = 0
        );";

            if (temIdentity)
            {
                sql += $" SET IDENTITY_INSERT [{bancoDestino}].dbo.[funcionarios] OFF;";
            }

            SqlCommand cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();

            string sqlRemoverAtivosDuplicados = $@"
    ;WITH CTE AS
    (
        SELECT *,
               ROW_NUMBER() OVER
               (
                   PARTITION BY cpf
                   ORDER BY ISNULL(admissao, CAST('{dataMaximaSmallDateTime}' AS smalldatetime)) ASC
               ) AS rn
        FROM [{bancoDestino}].dbo.[funcionarios]
        WHERE invisivel = 0
          AND cpf IS NOT NULL
          AND LTRIM(RTRIM(cpf)) <> ''
    )
    DELETE FROM CTE
    WHERE rn > 1;";

            SqlCommand cmdDelete = new SqlCommand(sqlRemoverAtivosDuplicados, conn);
            cmdDelete.ExecuteNonQuery();
        }
    }
}