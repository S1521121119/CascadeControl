using CascadeControl.Trees;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CascadeControl.Views.Diagram
{
    // 另存圖片：依目前的縮放倍率把整張樹狀圖存成 PNG 或 BMP。
    public partial class CascadeDiagramView
    {
        private const string DEFAULT_IMAGE_FILE_NAME = "Diagram";
        private const string IMAGE_FILE_FILTER = "PNG (*.png)|*.png|BMP (*.bmp)|*.bmp";

        #region 另存圖片

        /// <summary>
        /// 另存圖片的對話框開啟前觸發；修改 <see cref="CascadeSaveImageEventArgs.FileName"/> 可以換掉預設檔名（預設為 Diagram）。
        /// </summary>
        [Category("Cascade")]
        public event EventHandler<CascadeSaveImageEventArgs> SaveImageDialogOpening;

        /// <summary>
        /// 觸發 <see cref="SaveImageDialogOpening"/>。
        /// </summary>
        protected virtual void OnSaveImageDialogOpening(CascadeSaveImageEventArgs e) => SaveImageDialogOpening?.Invoke(this, e);

        /// <summary>
        /// 是否有樹可以存成圖片。
        /// </summary>
        [Browsable(false)]
        public bool CanSaveImage => Tree != null && !Tree.IsEmpty;

        /// <summary>
        /// 依目前的縮放倍率把整張樹狀圖（不只畫面上看得到的部分）存成圖片；副檔名是 .bmp 時存 BMP，其他存 PNG。
        /// </summary>
        /// <remarks>
        /// 展開、勾選、編號與子節點數量照目前的顯示；選取的紅框、多選與剪下的標示不畫進去。
        /// 圖的長邊超過繪圖上限時會等比例縮小。
        /// </remarks>
        /// <param name="filePath">存檔路徑。</param>
        /// <exception cref="ArgumentException"><paramref name="filePath"/> 為 null 或空字串。</exception>
        /// <exception cref="ExternalException">寫檔失敗。</exception>
        public void SaveImage(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentException("必須指定存檔路徑。", nameof(filePath));

            var format = string.Equals(Path.GetExtension(filePath), ".bmp", StringComparison.OrdinalIgnoreCase) ? ImageFormat.Bmp : ImageFormat.Png;

            using (var image = RenderFullImage())
            {
                image.Image.Save(filePath, format);
            }
        }

        /// <summary>
        /// 畫出和 <see cref="SaveImage"/> 相同的整張圖。
        /// </summary>
        /// <returns>圖；用完要 Dispose。沒有樹時為 null。</returns>
        public Bitmap CreateImage()
        {
            if (!CanSaveImage) return null;

            using (var image = RenderFullImage())
            {
                return new Bitmap(image.Image);
            }
        }

        private TreeImage RenderFullImage()
        {
            var checkSet = DisplayedCheckSet;
            var isChecked = checkSet == null ? (Func<MenuNode, bool>)null : checkSet.IsChecked;

            return TreeDrawer.RenderImageWithPlaceholder(_state.Tree, Font, isChecked, _uncheckedDisplay, null, IsExpanded, null, null, _zoomFactor, _showIndex, _showChildCount);
        }

        /// <summary>
        /// 開另存對話框讓使用者選擇檔名與格式（PNG 或 BMP），再呼叫 <see cref="SaveImage"/>；寫檔失敗時顯示錯誤訊息。
        /// </summary>
        /// <returns>有存檔時為 true；沒有樹、使用者取消或寫檔失敗時為 false。</returns>
        public bool SaveImageAs()
        {
            if (!CanSaveImage) return false;

            EndEdit(commit: true);

            var args = new CascadeSaveImageEventArgs(DEFAULT_IMAGE_FILE_NAME);
            OnSaveImageDialogOpening(args);

            var fileName = string.IsNullOrEmpty(args.FileName) ? DEFAULT_IMAGE_FILE_NAME : Path.GetFileNameWithoutExtension(args.FileName);
            string filePath;
            using (var dialog = new SaveFileDialog { Filter = IMAGE_FILE_FILTER, AddExtension = true, DefaultExt = "png", FileName = fileName })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return false;
                filePath = dialog.FileName;
            }

            try
            {
                SaveImage(filePath);
                return true;
            }
            catch (Exception ex) when (ex is ExternalException || ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                MessageBox.Show(FindForm(), ex.Message, "另存圖片", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        #endregion 另存圖片
    }
}