using System;
using System.Collections.Generic;
using System.Text;

namespace UnificatorDB.Models
{
    public class ValidationResult
    {
        public string Tabela { get; set; } = "";
        public int Banco1 { get; set; }
        public int Banco2 { get; set; }
        public int Banco3 { get; set; }
        public int Banco4 { get; set; }
        public int Banco5 { get; set; }
        public int TotalEsperado { get; set; }
        public int BancoUnificado { get; set; }
        public string Status { get; set; } = "";
    }
}