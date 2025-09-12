using Microsoft.Xrm.Sdk;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Forms;
using XrmToolBox.Extensibility;

namespace RolePrivilegeAnalyzer
{
    public partial class RolePrivilegeAnalyzerPlugin : PluginControlBase
    {
        private List<RolePrivilegeMatrix> matrixData = new List<RolePrivilegeMatrix>();

        public RolePrivilegeAnalyzerPlugin()
        {
            InitializeComponent();
        }

        private void btnLoad_Click(object sender, EventArgs e)
        {
            WorkAsync(new WorkAsyncInfo
            {
                Message = "Loading Roles & Privileges...",
                Work = (worker, args) =>
                {
                    var loader = new RolePrivilegeService(Service);
                    args.Result = loader.LoadRolesAndPrivileges();
                },
                PostWorkCallBack = (args) =>
                {
                    if (args.Error != null)
                    {
                        MessageBox.Show("[ERROR] " + args.Error.Message);
                        return;
                    }

                    matrixData = (List<RolePrivilegeMatrix>)args.Result;

                    if (matrixData == null || !matrixData.Any())
                    {
                        MessageBox.Show("[WARNING] No data returned from LoadRolesAndPrivileges()");
                        return;
                    }

                    DisplayMatrix(matrixData);
                }
            });
        }


        private void DisplayMatrix(List<RolePrivilegeMatrix> matrixData)
        {
            dataGridView1.Columns.Clear();
            dataGridView1.Rows.Clear();

            dataGridView1.Columns.Add("Privilege", "Privilege");
            foreach (var role in matrixData)
                dataGridView1.Columns.Add(role.RoleName, role.RoleName);

            var allPrivileges = matrixData.SelectMany(r => r.Privileges.Keys).Distinct().OrderBy(x => x);

            foreach (var priv in allPrivileges)
            {
                var row = new List<string> { priv };
                foreach (var role in matrixData)
                    row.Add(role.Privileges.ContainsKey(priv) ? role.Privileges[priv] : "None");

                dataGridView1.Rows.Add(row.ToArray());
            }

            HighlightConflicts();
        }

        private void HighlightConflicts()
        {
            foreach (DataGridViewRow row in dataGridView1.Rows)
            {
                var values = new HashSet<string>();
                foreach (DataGridViewCell cell in row.Cells.Cast<DataGridViewCell>().Skip(1))
                {
                    string val = cell.Value?.ToString();
                    if (!string.IsNullOrEmpty(val)) values.Add(val);

                    if (val == "Organization")
                        cell.Style.BackColor = Color.Orange;
                }

                if (values.Count > 1)
                {
                    foreach (DataGridViewCell cell in row.Cells.Cast<DataGridViewCell>().Skip(1))
                        cell.Style.BackColor = Color.Red;
                }
            }
        }

        private void btnExport_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "Excel files (*.xlsx)|*.xlsx" })
            {
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    ExportHelper.ExportToExcel(dataGridView1, sfd.FileName);
                    MessageBox.Show("Export completed!");
                }
            }
        }

        private void btnSearch_Click(object sender, EventArgs e)
        {
            string query = txtSearch.Text.ToLower();
            foreach (DataGridViewRow row in dataGridView1.Rows)
            {
                bool match = row.Cells[0].Value?.ToString().ToLower().Contains(query) == true
                             || row.Cells.Cast<DataGridViewCell>().Skip(1).Any(c => c.Value?.ToString().ToLower().Contains(query) == true);

                row.Visible = match;
            }
        }
    }
}
