using System;
using System.Windows.Forms;

namespace MindMap.Dialogs
{
    /// <summary>
    /// 新增文件時選擇 Note Mode 或 Task Mode 的對話框。
    /// </summary>
    internal partial class ModeSelectionModal : Form
    {
        public ModeSelectionModal()
        {
            InitializeComponent();
            AcceptButton = btnNoteMode;
        }

        /// <summary>
        /// 使用者選的模式；對話框回傳 <see cref="DialogResult.OK"/> 時有效。
        /// </summary>
        public DocumentMode SelectedMode { get; private set; }

        /// <remarks>沒有標題列的關閉按鈕（<c>ControlBox = false</c>），所以 Esc 自己處理成取消。</remarks>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return true;
            }

            return base.ProcessDialogKey(keyData);
        }

        private void BtnNoteMode_Click(object sender, EventArgs e) => Choose(DocumentMode.Note);

        private void BtnTaskMode_Click(object sender, EventArgs e) => Choose(DocumentMode.Task);

        private void Choose(DocumentMode mode)
        {
            SelectedMode = mode;
            DialogResult = DialogResult.OK;
        }
    }
}
