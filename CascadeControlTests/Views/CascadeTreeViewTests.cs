using CascadeControl.Common;
using CascadeControl.Trees;
using CascadeControl.Trees.Csv;
using CascadeControl.Views;
using CascadeControl.Views.Diagram;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static CascadeControlTests.Views.Columns.CascadeColumnsViewEditingTests;

namespace CascadeControlTests.Views
{
    /// <summary>
    /// <see cref="CascadeTreeView"/>：TreeView 的節點與選取跟著 <see cref="CascadeControl.State.CascadeState"/>，編輯指令改的是 State。
    /// </summary>
    [TestClass]
    public class CascadeTreeViewTests
    {
        private const string CSV = "Level1,Level2\r\nA,A1|A2\r\nB,\r\nC,\r\n";

        [TestMethod]
        public void SetTree_FromCsv_BuildsNodes_ClearRemovesThem() => Run(f =>
        {
            f.AssertNodes("A", "A/A1", "A/A2", "B", "C");
            Assert.AreSame(f.Node("A", "A1"), f.TreeNode("A", "A1").Tag);
            Assert.IsNull(f.View.SelectedNode);

            f.View.Clear();
            f.AssertNodes();
        });

        [TestMethod]
        public void Selection_SyncsBothWays_RaisesOnce() => Run(f =>
        {
            var texts = new List<string>();
            f.View.PathSeparator = "/";
            f.View.SelectedPathChanged += (s, e) => texts.Add(e.PathText);

            f.View.TrySelectNode(f.Node("A", "A1"));
            Assert.AreSame(f.TreeNode("A", "A1"), f.Native.SelectedNode);
            Assert.IsTrue(f.View.IsLeafSelected);

            f.Native.SelectedNode = f.TreeNode("B");
            Assert.AreSame(f.Node("B"), f.View.SelectedNode);
            CollectionAssert.AreEqual(new[] { "A/A1", "B" }, texts);
        });

        [TestMethod]
        public void SelectionBeforeHandle_IsAppliedWithoutExtraEvent() => RunOnSta(() =>
        {
            using (var view = new TestView())
            using (var form = new Form())
            {
                view.SetTree(MenuTreeCsvText.Parse(CSV, out _));
                var node = view.Tree.Root.Children[0].Children[1];
                view.TrySelectNode(node);

                var count = 0;
                view.SelectedPathChanged += (s, e) => count++;
                form.Controls.Add(view);
                form.Show();

                Assert.AreEqual(0, count);
                Assert.AreSame(node, view.SelectedNode);
                Assert.AreSame(node, ((TreeView)view).SelectedNode.Tag);
            }
        });

        [TestMethod]
        public void Focus_DoesNotSelect_ArrowSelectsFirst_EscapeClears() => Run(f =>
        {
            SendMessage(f.View.Handle, 0x0007, IntPtr.Zero, IntPtr.Zero);
            Assert.IsNull(f.View.SelectedNode);
            Assert.IsNull(f.Native.SelectedNode);

            Assert.IsTrue(f.View.Key(Keys.Down));
            Assert.AreSame(f.Node("A"), f.View.SelectedNode);

            Assert.IsTrue(f.View.Key(Keys.Escape));
            Assert.IsNull(f.Native.SelectedNode);
            Assert.IsFalse(f.View.Key(Keys.Escape), "沒有選取時交給表單");
        });

        [TestMethod]
        public void Collapse_MovesSelectionToParent_StepForwardReturns() => Run(f =>
        {
            f.View.TrySelectNode(f.Node("A", "A2"));
            f.TreeNode("A").Collapse();
            Assert.AreSame(f.Node("A"), f.View.SelectedNode);

            Assert.IsTrue(f.View.StepForward());
            Assert.AreSame(f.Native.SelectedNode.Tag, f.View.SelectedNode);
        });

        [TestMethod]
        public void SharedState_EditInOtherView_KeepsTreeNodesAndExpansion() => Run(f =>
        {
            using (var diagram = new CascadeDiagramView())
            {
                diagram.State = f.View.State;
                f.TreeNode("A").Expand();
                var a = f.TreeNode("A");
                var a1 = f.TreeNode("A", "A1");

                diagram.State.MoveNodes(new[] { f.Node("A") }, f.Node("C"));
                f.AssertNodes("B", "C", "C/A", "C/A/A1", "C/A/A2");
                Assert.AreSame(a, f.TreeNode("C", "A"));
                Assert.AreSame(a1, f.TreeNode("C", "A", "A1"));
                Assert.IsTrue(a.IsExpanded);
                Assert.AreSame(a, f.Native.SelectedNode);

                diagram.State.Undo();
                f.AssertNodes("A", "A/A1", "A/A2", "B", "C");
                Assert.AreSame(a, f.TreeNode("A"));

                diagram.State.GroupNodes(new[] { f.Node("A", "A2"), f.Node("B") }, "G");
                f.AssertNodes("G", "G/A2", "G/B", "A", "A/A1", "C");
            }
        });

        [TestMethod]
        public void ReadOnly_DefaultTrue_BlocksEditing() => Run(f =>
        {
            f.View.ReadOnly = true;
            f.View.TrySelectNode(f.Node("B"));

            Assert.IsTrue(new CascadeTreeView().ReadOnly);
            Assert.IsFalse(f.View.Cut() || f.View.Delete() || f.View.Paste(false) || f.View.PasteAsChild());
            Assert.IsFalse(f.View.BeginRename() || f.View.BeginInsert(false) || f.View.BeginCreateChild());
            Assert.IsFalse(f.View.Key(Keys.F2));
            f.AssertNodes("A", "A/A1", "A/A2", "B", "C");
        });

        [TestMethod]
        public void InsertCreateRename_ApplyToState_UndoRedo() => Run(f =>
        {
            f.View.TrySelectNode(f.Node("B"));
            f.Edit(() => f.View.BeginInsert(before: true), "X");
            f.AssertNodes("A", "A/A1", "A/A2", "X", "B", "C");
            Assert.AreSame(f.Node("X"), f.View.SelectedNode);

            f.Edit(f.View.BeginCreateChild, "X1");
            f.AssertNodes("A", "A/A1", "A/A2", "X", "X/X1", "B", "C");

            f.Edit(f.View.BeginRename, "Y");
            f.AssertNodes("A", "A/A1", "A/A2", "X", "X/Y", "B", "C");

            Assert.IsTrue(f.View.Undo() && f.View.Undo() && f.View.Undo());
            f.AssertNodes("A", "A/A1", "A/A2", "B", "C");
            Assert.IsTrue(f.View.Redo());
            f.AssertNodes("A", "A/A1", "A/A2", "X", "B", "C");
        });

        [TestMethod]
        public void CancelInsert_RemovesPlaceholder_NoHistory() => Run(f =>
        {
            f.View.TrySelectNode(f.Node("C"));
            Assert.IsTrue(f.View.BeginCreateChild());
            Assert.IsTrue(f.View.IsEditing);
            f.AssertNodes("A", "A/A1", "A/A2", "B", "C", "C/");

            f.View.EndEdit(commit: false);
            Assert.IsFalse(f.View.IsEditing || f.View.CanUndo);
            f.AssertNodes("A", "A/A1", "A/A2", "B", "C");
            Assert.AreSame(f.Node("C"), f.View.SelectedNode);
        });

        [TestMethod]
        public void NativeLabelEdit_BecomesRename() => Run(f =>
        {
            f.View.LabelEdit = true;
            f.TreeNode("B").BeginEdit();
            Application.DoEvents();

            Assert.IsTrue(f.View.IsEditing);
            f.EditBox().Text = "B2";
            f.View.EndEdit(commit: true);
            Assert.IsTrue(f.View.CanUndo);
            f.AssertNodes("A", "A/A1", "A/A2", "B2", "C");
        });

        [TestMethod]
        public void CutAndPasteAsChild() => Run(f =>
        {
            f.View.TrySelectNode(f.Node("A"));
            if (!f.View.Cut()) Assert.Inconclusive("剪貼簿被其他程式佔用。");
            f.AssertNodes("B", "C");

            f.View.TrySelectNode(f.Node("C"));
            Assert.IsTrue(f.View.PasteAsChild());
            f.AssertNodes("B", "C", "C/A", "C/A/A1", "C/A/A2");
        });

        [TestMethod]
        public void Mouse_ClickAndDoubleClick_RaiseCascadeEvents() => Run(f =>
        {
            var clicks = new List<string>();
            var activated = new List<string>();
            f.View.NodeMouseClick += (s, e) => clicks.Add($"{e.Button} {e.Node.Name} {ReferenceEquals(e.Node, f.View.SelectedNode)}");
            f.View.NodeActivated += (s, e) => activated.Add(e.PathText);

            var bounds = f.TreeNode("B").Bounds;
            var point = (IntPtr)(((bounds.Top + bounds.Height / 2) << 16) | (bounds.Left + 3));

            // TreeView 以實際的游標位置判斷點到哪個節點，投遞滑鼠訊息測不到，所以直接呼叫。
            f.View.ClickNode(f.TreeNode("B"), MouseButtons.Right, bounds.Left + 3, bounds.Top + bounds.Height / 2);
            CollectionAssert.AreEqual(new[] { "Right B True" }, clicks);

            // 完整的雙擊：按下、放開、雙擊按下、放開。
            PostMessage(f.View.Handle, 0x0201, (IntPtr)1, point);
            PostMessage(f.View.Handle, 0x0202, IntPtr.Zero, point);
            PostMessage(f.View.Handle, 0x0203, (IntPtr)1, point);
            PostMessage(f.View.Handle, 0x0202, IntPtr.Zero, point);
            Application.DoEvents();
            CollectionAssert.AreEqual(new[] { "B" }, activated);

            Assert.IsTrue(f.View.Key(Keys.Enter));
            Assert.AreEqual(2, activated.Count);
        });

        [TestMethod]
        public void CyclicSource_LoadsLazily() => Run(f =>
        {
            var x = new CyclicNode("X");
            f.View.State.SetTopLevelNodes(new[] { x });
            f.AssertNodes("X", "X/X");

            f.TreeNode("X").Expand();
            f.AssertNodes("X", "X/X", "X/X/X");

            Assert.IsTrue(f.View.TrySelectPath(new[] { x, x, x, x, x }));
            Assert.AreEqual(4, f.Native.SelectedNode.Level);
        });

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static void Run(Action<Fixture> test) => RunOnSta(() =>
        {
            using (var fixture = new Fixture()) test(fixture);
        });

        private sealed class CyclicNode : ICascadeNode
        {
            public CyclicNode(string name)
            {
                Name = name;
                Children = new[] { this };
            }

            public string Name { get; }

            public IReadOnlyList<ICascadeNode> Children { get; }
        }

        private sealed class TestView : CascadeTreeView
        {
            public void ClickNode(TreeNode node, MouseButtons button, int x, int y) =>
                OnNodeMouseClick(new TreeNodeMouseClickEventArgs(node, button, 1, x, y));

            public bool Key(Keys keys)
            {
                var message = new Message();
                return ProcessCmdKey(ref message, keys);
            }
        }

        private sealed class Fixture : IDisposable
        {
            private readonly Form _form = new Form { ShowInTaskbar = false };

            public Fixture()
            {
                View = new TestView { Dock = DockStyle.Fill, ReadOnly = false };
                _form.Controls.Add(View);
                View.SetTree(MenuTreeCsvText.Parse(CSV, out _));
                _form.Show();
            }

            public TestView View { get; }

            public TreeView Native => View;

            public MenuNode Node(params string[] names)
            {
                var node = View.Tree.Root;
                foreach (var name in names) node = node.Children.Single(child => child.Name == name);
                return node;
            }

            public TreeNode TreeNode(params string[] names)
            {
                TreeNode node = null;
                foreach (var name in names) node = (node?.Nodes ?? View.Nodes).Cast<TreeNode>().Single(child => child.Text == name);
                return node;
            }

            public TextBox EditBox() => View.Controls.OfType<TextBox>().Single();

            public void Edit(Func<bool> begin, string name)
            {
                Assert.IsTrue(begin());
                EditBox().Text = name;
                View.EndEdit(commit: true);
                Assert.IsFalse(View.IsEditing);
            }

            public void AssertNodes(params string[] expected) => CollectionAssert.AreEqual(expected, Paths(View.Nodes, "").ToArray());

            private static IEnumerable<string> Paths(TreeNodeCollection nodes, string prefix) =>
                nodes.Cast<TreeNode>().SelectMany(node => new[] { prefix + node.Text }.Concat(Paths(node.Nodes, prefix + node.Text + "/")));

            public void Dispose() => _form.Dispose();
        }
    }
}
