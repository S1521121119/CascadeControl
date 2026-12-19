using CascadeControl.Trees;
using CascadeControl.Trees.Csv;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace MindMap.Dialogs
{
    /// <summary>
    /// 手動輸入或貼上 CSV 文字，解析成樹；格式和開啟的 CSV 檔相同，表頭可省略。
    /// </summary>
    internal partial class ImportCsv : Form
    {
        public ImportCsv()
        {
            InitializeComponent();
            txtCsv.Text = "Level1,Level2,Level3" + Environment.NewLine;
            txtCsv.SelectionStart = txtCsv.TextLength;
            ActiveControl = txtCsv;
        }

        /// <summary>按下 Import 後解析出的樹。</summary>
        public MenuTree Tree { get; private set; }

        private void BtnImport_Click(object sender, EventArgs e)
        {
            var tree = MenuTreeCsvText.Parse(txtCsv.Text, out IList<string> warnings);
            if (tree.IsEmpty)
            {
                MessageBox.Show(this, "No nodes to import.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 有警告時讓使用者決定要不要照樣匯入；取消就回去改文字。
            if (warnings.Count > 0)
            {
                var message = string.Join(Environment.NewLine, warnings) + Environment.NewLine + Environment.NewLine + "Import anyway?";
                if (MessageBox.Show(this, message, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            }

            Tree = tree;
            DialogResult = DialogResult.OK;
        }
    }
}