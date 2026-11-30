using CascadeControl.State;
using CascadeControl.Trees;
using CascadeControl.Views.Diagram;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CascadeControlTests.Views.Diagram
{
    /// <summary>
    /// <see cref="CascadeDiagramView"/> 方塊左側勾選框的滑鼠操作：照 Columns 的規則切換勾選、不改選取、Shift＋點連同子孫。
    /// </summary>
    [TestClass]
    public class CascadeDiagramViewCheckBoxTests
    {
        [TestMethod]
        public void Click_OnCheckBox_TogglesWithoutChangingSelection_AndRaisesNodeMouseClickAfterToggle()
        {
            using (var view = CreateView(out var tree))
            {
                var a1 = Find(tree, "B");
                var raisedChecked = (bool?)null;
                view.NodeMouseClick += (s, e) => raisedChecked = view.CheckSet.IsChecked(a1);

                view.Click(PointOnCheckBox(view, a1));

                Assert.IsTrue(view.CheckSet.IsChecked(a1));
                Assert.IsNull(view.SelectedNode, "不改選取");
                Assert.AreEqual(true, raisedChecked, "訂閱端看到的是切換之後的狀態");

                view.Click(PointOnCheckBox(view, a1));
                Assert.IsFalse(view.CheckSet.IsChecked(a1));
            }
        }

        [TestMethod]
        public void ShiftClick_OnCheckBox_ChecksSubtree_ThenUnchecksAll()
        {
            using (var view = CreateView(out var tree))
            {
                var a = Find(tree, "A");
                view.ShiftDown = true;

                view.Click(PointOnCheckBox(view, a));
                Assert.IsTrue(view.CheckSet.IsFullyChecked(a));
                Assert.IsTrue(view.CheckSet.IsChecked(Find(tree, "A", "a1")));

                view.Click(PointOnCheckBox(view, a));
                Assert.IsFalse(view.CheckSet.IsChecked(a));
                Assert.IsFalse(view.CheckSet.IsChecked(Find(tree, "A", "a1")));
            }
        }

        [TestMethod]
        public void ShiftClick_OnCheckBox_DoesNotStartPan_EvenWithFreePan()
        {
            using (var view = CreateView(out var tree))
            {
                var a1 = Find(tree, "B");
                var start = PointOnCheckBox(view, a1);
                view.ShiftDown = true;
                view.PanKeyDown = true;
                view.Offset(out var before);

                view.Down(start);
                view.Move(new Point(start.X + 60, start.Y + 25));
                view.Up(start);

                view.Offset(out var after);
                Assert.AreEqual(before, after, "沒有平移");
                Assert.IsTrue(view.CheckSet.IsChecked(a1), "照樣切換勾選");
            }
        }

        [TestMethod]
        public void DoubleClick_OnCheckBox_TogglesAgain_WithoutNodeMouseDoubleClick()
        {
            using (var view = CreateView(out var tree))
            {
                var a1 = Find(tree, "B");
                var doubleClicks = 0;
                view.NodeMouseDoubleClick += (s, e) => doubleClicks++;
                var point = PointOnCheckBox(view, a1);

                view.Click(point);
                view.DoubleClick(point);

                Assert.IsFalse(view.CheckSet.IsChecked(a1), "第二下當成第二次切換");
                Assert.AreEqual(0, doubleClicks);
            }
        }

        [TestMethod]
        public void PressOnCheckBox_TogglesImmediately_EvenIfReleasedElsewhere()
        {
            using (var view = CreateView(out var tree))
            {
                var a1 = Find(tree, "B");
                var start = PointOnCheckBox(view, a1);

                view.Down(start);
                Assert.IsTrue(view.CheckSet.IsChecked(a1), "按下就切換");

                view.Up(new Point(start.X + 200, start.Y));
                Assert.IsTrue(view.CheckSet.IsChecked(a1), "放開不再切換");
            }
        }

        [TestMethod]
        public void GetCheckBoxAt_WithoutShowChecks_ReturnsNull()
        {
            using (var view = CreateView(out var tree))
            {
                var a1 = Find(tree, "B");
                var point = PointOnCheckBox(view, a1);

                view.ShowChecks = false;

                Assert.IsNull(view.GetCheckBoxAt(point));
            }
        }

        private static MenuNode Find(MenuTree tree, params string[] names)
        {
            var node = tree.Root;
            foreach (var name in names) node = node.Children.Single(child => child.Name == name);
            return node;
        }

        private static Point PointOnCheckBox(CascadeDiagramView view, MenuNode node)
        {
            for (var y = 0; y < view.ClientSize.Height; y++)
            {
                for (var x = 0; x < view.ClientSize.Width; x++)
                {
                    if (ReferenceEquals(view.GetCheckBoxAt(new Point(x, y)), node)) return new Point(x, y);
                }
            }

            Assert.Fail("圖上找不到 " + node.Name + " 的勾選框");
            return Point.Empty;
        }

        private static CheckBoxProbeView CreateView(out MenuTree tree)
        {
            tree = new MenuTree();
            tree.ExpandAndAddPaths("A", "a1|a2");
            tree.AddPath(new[] { "B" });

            var view = new CheckBoxProbeView { Size = new Size(600, 400), ShowChecks = true };
            view.SetTree(tree);
            return view;
        }

        private sealed class CheckBoxProbeView : CascadeDiagramView
        {
            public MenuCheckSet CheckSet => ((CascadeCheckableState)State).CheckSet;

            public bool ShiftDown { get; set; }

            public bool PanKeyDown { get; set; }

            internal override bool IsShiftKeyDown => ShiftDown;

            internal override bool IsPanKeyDown => PanKeyDown;

            public void Offset(out PointF offset) => GetTransform(out _, out offset);

            public void Down(Point location) => OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0));

            public void Move(Point location) => OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, location.X, location.Y, 0));

            public void Up(Point location)
            {
                var args = new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0);
                OnMouseClick(args);
                OnMouseUp(args);
            }

            public void Click(Point location)
            {
                Down(location);
                Up(location);
            }

            public void DoubleClick(Point location)
            {
                Down(location);
                var args = new MouseEventArgs(MouseButtons.Left, 2, location.X, location.Y, 0);
                OnMouseDoubleClick(args);
                OnMouseUp(args);
            }
        }
    }
}
