using CascadeControl.Trees;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace CascadeControlTests.Trees
{
    [TestClass]
    public class MenuCheckMarksTests
    {
        [DataTestMethod]
        [DataRow("[]A", "A", false)]
        [DataRow("[ ]A", "A", false)]
        [DataRow("[ ] A", "A", false)]
        [DataRow("[  x ] A", "A", true)]
        [DataRow("[X]A", "A", true)]
        [DataRow("[ . ] A", "A", true)]
        [DataRow("  [ . ] C", "C", true)]
        [DataRow("[ ] [x] foo", "[x] foo", false)]
        public void TryParseName_Marked_ParsesTextAndState(string name, string expectedText, bool expectedChecked)
        {
            Assert.IsTrue(MenuCheckMarks.TryParseName(name, out var text, out var isChecked));
            Assert.AreEqual(expectedText, text);
            Assert.AreEqual(expectedChecked, isChecked);
        }

        [DataTestMethod]
        [DataRow("A")]
        [DataRow("[ ]")]
        [DataRow("[x]   ")]
        [DataRow("[y] A")]
        [DataRow("")]
        [DataRow(null)]
        public void TryParseName_Unmarked_ReturnsFalse(string name)
        {
            Assert.IsFalse(MenuCheckMarks.TryParseName(name, out _, out _));
        }

        [TestMethod]
        public void TryRemoveMarks_MixedWhitespace_BuildsTreeAndChecks()
        {
            var marked = new MenuTree();
            marked.AddPath("[]A");
            marked.AddPath("[ X ]B");
            marked.AddPath("  [ . ] C", "[x] D");

            Assert.IsTrue(MenuCheckMarks.TryRemoveMarks(marked, out var tree, out var checks));

            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, tree.TopLevelNodes.Select(n => n.Name).ToArray());
            Assert.IsFalse(checks.IsChecked(tree.TopLevelNodes[0]));
            Assert.IsTrue(checks.IsChecked(tree.TopLevelNodes[1]));
            Assert.IsTrue(checks.IsChecked(tree.TopLevelNodes[2]));
            Assert.IsTrue(checks.IsChecked(tree.TopLevelNodes[2].Children[0]));
            Assert.AreEqual(0, checks.History.UndoCount);
        }

        [TestMethod]
        public void TryRemoveMarks_ParentUncheckedChildChecked_ParentBecomesChecked()
        {
            var marked = new MenuTree();
            marked.AddPath("[ ] P", "[x] Child");

            Assert.IsTrue(MenuCheckMarks.TryRemoveMarks(marked, out var tree, out var checks));
            Assert.IsTrue(checks.IsChecked(tree.TopLevelNodes[0]));
        }

        [TestMethod]
        public void TryRemoveMarks_LeafPartialMark_TreatedAsChecked()
        {
            var marked = new MenuTree();
            marked.AddPath("[.] Leaf");

            Assert.IsTrue(MenuCheckMarks.TryRemoveMarks(marked, out var tree, out var checks));
            Assert.IsTrue(checks.IsChecked(tree.TopLevelNodes[0]));
        }

        [TestMethod]
        public void TryRemoveMarks_NodeWithoutMark_ReturnsFalse()
        {
            var marked = new MenuTree();
            marked.AddPath("[ ] A");
            marked.AddPath("[ ] B", "plain");

            Assert.IsFalse(MenuCheckMarks.TryRemoveMarks(marked, out var tree, out var checks));
            Assert.IsNull(tree);
            Assert.IsNull(checks);
        }

        [TestMethod]
        public void TryRemoveMarks_MarkWithoutText_ReturnsFalse()
        {
            var marked = new MenuTree();
            marked.AddPath("[ ]");

            Assert.IsFalse(MenuCheckMarks.TryRemoveMarks(marked, out _, out _));
        }

        [TestMethod]
        public void TryRemoveMarks_SiblingsCollideAfterRemoval_ReturnsFalse()
        {
            var marked = new MenuTree();
            marked.AddPath("[ ] A");
            marked.AddPath("[x] A");

            Assert.IsFalse(MenuCheckMarks.TryRemoveMarks(marked, out _, out _));
        }

        [TestMethod]
        public void TryRemoveMarks_EmptyTree_ReturnsFalse()
        {
            Assert.IsFalse(MenuCheckMarks.TryRemoveMarks(new MenuTree(), out _, out _));
        }

        [TestMethod]
        public void AddMarks_WritesThreeStates()
        {
            var tree = new MenuTree();
            var x1 = tree.AddPath("Done", "x1");
            var x2 = tree.AddPath("Done", "x2");
            var y1 = tree.AddPath("Partial", "y1");
            tree.AddPath("Partial", "y2");
            tree.AddPath("Todo", "z1");
            var checks = new MenuCheckSet(tree);
            checks.Check(x1);
            checks.Check(x2);
            checks.Check(y1);

            var marked = MenuCheckMarks.AddMarks(checks);

            CollectionAssert.AreEqual(new[] { "[x] Done", "[.] Partial", "[ ] Todo" }, marked.TopLevelNodes.Select(n => n.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "[x] x1", "[x] x2" }, marked.TopLevelNodes[0].Children.Select(n => n.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "[x] y1", "[ ] y2" }, marked.TopLevelNodes[1].Children.Select(n => n.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "[ ] z1" }, marked.TopLevelNodes[2].Children.Select(n => n.Name).ToArray());
        }

        [TestMethod]
        public void AddMarks_ThenTryRemoveMarks_RoundTrips()
        {
            var tree = new MenuTree();
            var child = tree.AddPath("[x] foo", "child");
            tree.AddPath("[x] foo", "other");
            tree.AddPath("B");
            var checks = new MenuCheckSet(tree);
            checks.Check(child);

            Assert.IsTrue(MenuCheckMarks.TryRemoveMarks(MenuCheckMarks.AddMarks(checks), out var restored, out var restoredChecks));

            Assert.AreEqual("[x] foo", restored.TopLevelNodes[0].Name);
            Assert.AreEqual("B", restored.TopLevelNodes[1].Name);
            Assert.AreEqual(checks.Count, restoredChecks.Count);
            Assert.IsTrue(restoredChecks.IsChecked(restored.TopLevelNodes[0].Children[0]));
            Assert.IsFalse(restoredChecks.IsChecked(restored.TopLevelNodes[0].Children[1]));
            Assert.IsFalse(restoredChecks.IsChecked(restored.TopLevelNodes[1]));
        }
    }
}
