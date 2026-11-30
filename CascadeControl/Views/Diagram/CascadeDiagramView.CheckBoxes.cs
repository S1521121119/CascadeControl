using CascadeControl.Trees;
using System.Drawing;
using System.Windows.Forms;

namespace CascadeControl.Views.Diagram
{
    // 方塊左側的勾選框：左鍵點一下照 Columns 的規則切換勾選，滑鼠移上去畫 Hot、按著畫 Pressed。
    public partial class CascadeDiagramView
    {
        // 左鍵按下時所在勾選框的節點；放開時仍在同一個勾選框上才算一次點擊。
        private MenuNode _checkBoxPress;

        // 滑鼠目前停在哪個勾選框上；用來在圖上蓋一層 Hot 外觀。
        private MenuNode _hotCheckBox;

        internal virtual bool IsShiftKeyDown => (ModifierKeys & Keys.Shift) != 0;

        /// <summary>
        /// 控制項上的某一點落在哪個節點的勾選框上，已考慮捲動位置與縮放。
        /// </summary>
        /// <param name="clientLocation">控制項的用戶區座標。</param>
        /// <returns>勾選框所屬的節點；沒顯示勾選框（<see cref="ShowChecks"/> 為 false 或沒有勾選資訊）或沒點到時為 null。</returns>
        public MenuNode GetCheckBoxAt(Point clientLocation)
        {
            var checkSet = DisplayedCheckSet;
            if (checkSet == null || _image == null) return null;

            var node = _image.GetCheckBoxAt(ToImagePoint(clientLocation));
            return node != null && checkSet.Contains(node) ? node : null;
        }

        // 左鍵按在勾選框上：記下是哪一個，這一下不框選、不拖曳、不改選取。
        private bool BeginCheckBoxPress(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _edit != null) return false;

            var node = GetCheckBoxAt(e.Location);
            if (node == null) return false;

            _checkBoxPress = node;
            _press = null;
            if (_move != null) EndMovePress(apply: false);
            Focus();
            InvalidateCheckBox(node);
            return true;
        }

        // 放開時還在同一個勾選框上就切換勾選；回傳 true 表示這次點擊是勾選框的。
        private bool TryToggleCheckBox(MouseEventArgs e)
        {
            var pressed = _checkBoxPress;
            if (pressed == null) return false;

            if (e.Button == MouseButtons.Left && ReferenceEquals(GetCheckBoxAt(e.Location), pressed))
            {
                CascadeCheckBox.Toggle(DisplayedCheckSet, pressed, IsShiftKeyDown);
                OnNodeMouseClick(CreateMouseEventArgs(pressed, e));
            }

            return true;
        }

        // 連點兩下時第二下只會送 DoubleClick，當成第二次切換；不觸發 NodeMouseDoubleClick。
        private bool TryToggleCheckBoxOnDoubleClick(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return false;

            var node = GetCheckBoxAt(e.Location);
            if (node == null) return false;

            CascadeCheckBox.Toggle(DisplayedCheckSet, node, IsShiftKeyDown);
            return true;
        }

        private void EndCheckBoxPress()
        {
            var node = _checkBoxPress;
            _checkBoxPress = null;
            if (node != null) InvalidateCheckBox(node);
        }

        private void UpdateHotCheckBox(Point clientLocation)
        {
            var node = _isPanning || _move != null || _press != null ? null : GetCheckBoxAt(clientLocation);
            SetHotCheckBox(node);
        }

        private void SetHotCheckBox(MenuNode node)
        {
            if (ReferenceEquals(_hotCheckBox, node)) return;

            var previous = _hotCheckBox;
            _hotCheckBox = node;
            InvalidateCheckBox(previous);
            InvalidateCheckBox(node);
        }

        private void InvalidateCheckBox(MenuNode node)
        {
            var bounds = FindImageNode(node)?.CheckBoxBounds ?? RectangleF.Empty;
            if (bounds.IsEmpty) return;

            Invalidate(Rectangle.Inflate(ToClientRectangle(bounds), 1, 1));
        }

        // 在圖上蓋一層 Hot 或 Pressed 的勾選框，滑鼠移動時不用重畫整張圖。
        private void PaintHotCheckBox(Graphics graphics)
        {
            var node = _hotCheckBox;
            var checkSet = DisplayedCheckSet;
            if (node == null || checkSet == null || !checkSet.Contains(node)) return;

            var bounds = FindImageNode(node)?.CheckBoxBounds ?? RectangleF.Empty;
            if (bounds.IsEmpty) return;

            var pressed = ReferenceEquals(_checkBoxPress, node);
            var state = CascadeCheckBox.StateOf(checkSet.IsChecked(node), checkSet.IsFullyChecked(node), hot: !pressed, pressed: pressed);
            CascadeCheckBox.Draw(graphics, ToClientRectangleF(bounds), state);
        }
    }
}
