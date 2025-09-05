using System.Windows.Forms;
using ClosedXML.Excel;

namespace RolePrivilegeAnalyzer
{
    public static class ExportHelper
    {
        public static void ExportToExcel(DataGridView dgv, string filePath)
        {
            using (var wb = new XLWorkbook())
            {
                var ws = wb.Worksheets.Add("Role Privileges");

                // Headers
                for (int i = 0; i < dgv.Columns.Count; i++)
                {
                    ws.Cell(1, i + 1).Value = dgv.Columns[i].HeaderText;
                }

                // Rows
                for (int i = 0; i < dgv.Rows.Count; i++)
                {
                    for (int j = 0; j < dgv.Columns.Count; j++)
                    {
                        ws.Cell(i + 2, j + 1).Value = dgv.Rows[i].Cells[j].Value?.ToString();
                    }
                }

                wb.SaveAs(filePath);
            }
        }
    }
}
