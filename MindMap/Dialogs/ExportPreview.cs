using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MindMap.Dialogs
{
    /// <summary>
    /// 匯出前的預覽：顯示圖片或樹狀文字，可以存檔或複製到剪貼簿。
    /// </summary>
    internal partial class ExportPreview : Form
    {
        private const string IMAGE_FILTER = "PNG (*.png)|*.png";
        private const string TEXT_FILTER = "Text (*.txt)|*.txt|All files (*.*)|*.*";

        private readonly Bitmap _image;
        private readonly string _text;
        private readonly string _fileName;

        private ExportPreview(Bitmap image, string text, string fileName)
        {
            InitializeComponent();
            ActiveControl = btnCopy;
            _image = image;
            _text = text;
            _fileName = fileName;
        }

        /// <summary>
        /// 預覽圖片；<paramref name="image"/> 交給對話框，關閉時一起 Dispose。
        /// </summary>
        /// <param name="fileName">存檔對話框的預設檔名。</param>
        public static ExportPreview ForImage(Bitmap image, string fileName)
        {
            var dialog = new ExportPreview(image ?? throw new ArgumentNullException(nameof(image)), null, fileName) { Text = "Export Image" };
            dialog.pnlPreview.Controls.Add(new PictureBox { Image = image, SizeMode = PictureBoxSizeMode.AutoSize });
            return dialog;
        }

        /// <summary>
        /// 預覽樹狀文字。
        /// </summary>
        /// <param name="fileName">存檔對話框的預設檔名。</param>
        public static ExportPreview ForText(string text, string fileName)
        {
            var dialog = new ExportPreview(null, text ?? throw new ArgumentNullException(nameof(text)), fileName) { Text = "Export Tree" };
            dialog.pnlPreview.Controls.Add(new TextBox
            {
                Text = text,
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                Font = new Font("Consolas", 11F),
                Dock = DockStyle.Fill,
            });
            return dialog;
        }

        private bool IsImage => _image != null;

        private void BtnSave_Click(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = IsImage ? IMAGE_FILTER : TEXT_FILTER,
                DefaultExt = IsImage ? "png" : "txt",
                AddExtension = true,
                FileName = _fileName,
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    if (IsImage) _image.Save(dialog.FileName, ImageFormat.Png);
                    else File.WriteAllText(dialog.FileName, _text, new UTF8Encoding(true));
                }
                catch (Exception ex) when (ex is ExternalException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnCopy_Click(object sender, EventArgs e)
        {
            try
            {
                if (IsImage) Clipboard.SetImage(_image);
                else Clipboard.SetText(_text);
            }
            catch (ExternalException ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}