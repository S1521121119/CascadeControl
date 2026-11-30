using CascadeControl.Trees;
using System.Drawing;
using System.Windows.Forms;

namespace CascadeControl.Views.Diagram
{
    // 方塊左側的勾選框：左鍵一按下就照 Columns 的規則切換勾選。
    public partial class CascadeDiagramView
    {
        internal virtual bool IsShiftKeyDown => (ModifierKeys & Keys.Shift) != 0;

        /// <summary>
        /// 控制項上的某一點落在哪個節點的勾選框上，已考慮捲動位置與縮放。
        /// </summary>
        /// <param name="clientLocation">控制項的用戶區座標。</param>
        /// <returns>勾選框所屬的節點；沒顯示勾選框（<see cref="ShowChecks"/> 為 false 或沒有勾選資訊）或沒點到時為 null。</returns>
        public MenuNode GetCheckBoxAt(Point clientLocation)
        {
            if (DisplayedCheckSet == null || _image == null) return null;

            return _image.GetCheckBoxAt(ToImagePoint(clientLocation));
        }

        // 左鍵按在勾選框上：按下就切換（連點兩下的第二下也有 MouseDown，所以會再切換一次），
        // 並略過這一下的點擊，不框選、不拖曳、不改選取、不觸發 NodeMouseDoubleClick。
        private bool ToggleCheckBoxOnPress(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _edit != null) return false;

            var node = GetCheckBoxAt(e.Location);
            if (node == null) return false;

            _swallowClick = true;
            _press = null;
            if (_move != null) EndMovePress(apply: false);
            Focus();

            CascadeCheckBox.Toggle(DisplayedCheckSet, node, IsShiftKeyDown);
            OnNodeMouseClick(CreateMouseEventArgs(node, e));
            return true;
        }
    }
}
