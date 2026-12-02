using System;

namespace CascadeControl.Views.Diagram
{
    /// <summary>
    /// <see cref="CascadeDiagramView.SaveImageDialogOpening"/> 的事件參數：另存圖片對話框預設的檔名。
    /// </summary>
    public class CascadeSaveImageEventArgs : EventArgs
    {
        /// <summary>
        /// 建立事件參數。
        /// </summary>
        /// <param name="fileName">預設的檔名。</param>
        public CascadeSaveImageEventArgs(string fileName)
        {
            FileName = fileName;
        }

        /// <summary>
        /// 對話框預設的檔名；可以帶路徑與副檔名，只取不含副檔名的檔名部分，副檔名依對話框選的格式（.png 或 .bmp）決定。
        /// </summary>
        public string FileName { get; set; }
    }
}
