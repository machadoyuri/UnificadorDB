using System.Collections.Generic;

namespace UnificatorDB.Models
{
    public class TableComparisonResult
    {
        public string TableName { get; set; } = "";
        public Dictionary<string, int> CountsByDatabase { get; set; } = new Dictionary<string, int>();
        public int Total { get; set; }
    }
}