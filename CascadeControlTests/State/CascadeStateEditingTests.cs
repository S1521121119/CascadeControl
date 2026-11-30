using CascadeControl.State;
using CascadeControl.Trees;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CascadeControlTests.State
{
    /// <summary>
    /// <see cref="CascadeState"/> 的編輯方法：改完的樹形、選取、<see cref="CascadeState.TreeEdited"/> 與 <see cref="CascadeState.History"/>。不需要 WinForms。
    /// </summary>
    [TestClass]
    public class CascadeStateEditingTests
    {
        [TestMethod]
        public void InsertNode_UsesUniqueName_SelectsIt_AndCanBeUndone()
        {
            var f = new Fixture();

            var inserted = f.State.InsertNode(f.Tree.Root, 1, "B");

            Assert.AreEqual("B - 2", inserted.Name);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B - 2", "B", "C" }, f.Paths());
            Assert.AreSame(inserted, f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Insert, inserted);
            Assert.AreEqual(1, f.State.History.UndoCount);

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
        }

        [TestMethod]
        public void EditMethods_TargetOutsideTree_DoNothing()
        {
            var f = new Fixture();
            var stranger = new MenuTree().AddPath(new[] { "X" });

            Assert.IsNull(f.State.InsertNode(stranger, 0, "N"));
            Assert.IsNull(f.State.CreateChild(stranger, "N"));
            Assert.IsNull(f.State.RenameNode(stranger, "N"));
            Assert.AreEqual(0, f.State.PasteNodes(stranger, 0, new[] { f.Node("B") }).Count);
            Assert.IsFalse(f.State.DeleteNodes(new[] { stranger }));
            Assert.IsFalse(f.State.CutNodes(new[] { stranger }));

            Assert.AreEqual(0, f.Edits.Count);
            Assert.AreEqual(0, f.State.History.UndoCount);
        }

        [TestMethod]
        public void EditMethods_WithoutTree_DoNothing()
        {
            var f = new Fixture();
            var b = f.Node("B");
            f.State.SetTopLevelNodes(f.Tree.TopLevelNodes);

            Assert.IsNull(f.State.InsertNode(f.Tree.Root, 0, "N"));
            Assert.IsNull(f.State.RenameNode(b, "N"));
            Assert.IsFalse(f.State.DeleteNodes(new[] { b }));
            Assert.AreEqual(0, f.Edits.Count);
        }

        [TestMethod]
        public void CreateChild_OnlyOnLeaf()
        {
            var f = new Fixture();

            Assert.IsNull(f.State.CreateChild(f.Node("A"), "N"), "已經有子節點");

            var child = f.State.CreateChild(f.Node("B"), "N");
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "B/N", "C" }, f.Paths());
            Assert.AreSame(child, f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.CreateChild, child);
        }

        [TestMethod]
        public void RenameNode_SameName_IsNoEdit_ClashingName_GetsSuffix()
        {
            var f = new Fixture();
            var b = f.Node("B");

            Assert.IsNull(f.State.RenameNode(b, "B"));
            Assert.AreEqual(0, f.Edits.Count);
            Assert.AreEqual(0, f.State.History.UndoCount);

            var renamed = f.State.RenameNode(b, "C");
            Assert.AreSame(b, renamed);
            Assert.AreEqual("C - 2", renamed.Name);
            Assert.AreSame(renamed, f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Rename, renamed);

            Assert.IsNotNull(f.State.Undo());
            Assert.AreEqual("B", b.Name);
        }

        [TestMethod]
        public void PasteNodes_CopiesSubtreesInOrder_SelectsFirst()
        {
            var f = new Fixture();
            var a = f.Node("A");
            var c = f.Node("C");

            var pasted = f.State.PasteNodes(f.Tree.Root, 3, new[] { a, c });

            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C", "A - 2", "A - 2/A1", "A - 2/A2", "C - 2" }, f.Paths());
            Assert.AreEqual(2, pasted.Count);
            Assert.AreNotSame(a, pasted[0], "貼上的是複本");
            Assert.AreSame(pasted[0], f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Paste, pasted.ToArray());
            Assert.AreEqual(1, f.State.History.UndoCount, "貼上多個算一步");
        }

        [TestMethod]
        public void DeleteNodes_SelectsNextSibling_ThenPrevious_ThenParent()
        {
            var f = new Fixture();
            var a1 = f.Node("A/A1");
            var a2 = f.Node("A/A2");

            Assert.IsTrue(f.State.DeleteNodes(new[] { a1 }));
            Assert.AreSame(a2, f.State.SelectedNode, "下一個兄弟");
            f.AssertSingleEdit(CascadeEditAction.Delete, a1);

            f.Edits.Clear();
            Assert.IsTrue(f.State.DeleteNodes(new[] { a2 }));
            Assert.AreSame(f.Node("A"), f.State.SelectedNode, "一個都不剩時選父節點");

            Assert.IsTrue(f.State.DeleteNodes(new[] { f.Node("C") }));
            Assert.AreSame(f.Node("B"), f.State.SelectedNode, "沒有下一個時選前一個");
            CollectionAssert.AreEqual(new[] { "A", "B" }, f.Paths());
        }

        [TestMethod]
        public void DeleteNodes_FromDifferentParents_RemovesAll_OneUndoRestores()
        {
            var f = new Fixture();
            var a1 = f.Node("A/A1");
            var b = f.Node("B");

            Assert.IsTrue(f.State.DeleteNodes(new[] { a1, b }));
            CollectionAssert.AreEqual(new[] { "A", "A/A2", "C" }, f.Paths());
            f.AssertSingleEdit(CascadeEditAction.Delete, a1, b);
            Assert.AreSame(f.Node("A/A2"), f.State.SelectedNode, "選第一個節點原位置的下一個兄弟");
            Assert.AreEqual(1, f.State.History.UndoCount, "算同一步");

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            CollectionAssert.AreEquivalent(new[] { a1, b }, f.Edits.Last().Nodes.ToArray(), "復原時兩個節點都列出來");

            Assert.IsNotNull(f.State.Redo());
            CollectionAssert.AreEqual(new[] { "A", "A/A2", "C" }, f.Paths());
        }

        [TestMethod]
        public void DeleteNodes_WithAncestor_DescendantCountedOnce()
        {
            var f = new Fixture();
            var a = f.Node("A");

            Assert.IsTrue(f.State.DeleteNodes(new[] { f.Node("A/A1"), a }));
            CollectionAssert.AreEqual(new[] { "B", "C" }, f.Paths());
            f.AssertSingleEdit(CascadeEditAction.Delete, a);

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
        }

        [TestMethod]
        public void MoveNodes_AppendsUnderNewParent_SelectsFirst_UndoRedoRestorePositions()
        {
            var f = new Fixture();
            var a1 = f.Node("A/A1");
            var b = f.Node("B");

            CollectionAssert.AreEqual(new[] { a1, b }, f.State.MoveNodes(new[] { a1, b }, f.Node("C")).ToArray());
            CollectionAssert.AreEqual(new[] { "A", "A/A2", "C", "C/A1", "C/B" }, f.Paths());
            Assert.AreSame(a1, f.State.SelectedNode);
            Assert.AreEqual(2, a1.Depth);
            f.AssertSingleEdit(CascadeEditAction.Move, a1, b);

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.AreEqual(2, a1.Depth);
            Assert.AreEqual(1, b.Depth);

            Assert.IsNotNull(f.State.Redo());
            CollectionAssert.AreEqual(new[] { "A", "A/A2", "C", "C/A1", "C/B" }, f.Paths());
        }

        [TestMethod]
        public void MoveNodes_WithinSameParent_GoesToEnd_UndoRestoresOrder()
        {
            var f = new Fixture();

            Assert.AreEqual(1, f.State.MoveNodes(new[] { f.Node("A") }, f.Tree.Root).Count);
            CollectionAssert.AreEqual(new[] { "B", "C", "A", "A/A1", "A/A2" }, f.Paths());

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
        }

        [TestMethod]
        public void MoveNodes_NameClash_AddsSuffix_UndoRestoresName()
        {
            var f = new Fixture();
            f.State.InsertNode(f.Node("C"), 0, "A1");
            var a1 = f.Node("A/A1");

            f.State.MoveNodes(new[] { a1 }, f.Node("C"));
            Assert.AreEqual("A1 - 2", a1.Name);
            CollectionAssert.AreEqual(new[] { "A", "A/A2", "B", "C", "C/A1", "C/A1 - 2" }, f.Paths());

            Assert.IsNotNull(f.State.Undo());
            Assert.AreEqual("A1", a1.Name);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C", "C/A1" }, f.Paths());
        }

        [TestMethod]
        public void MoveNodes_IntoItselfOrDescendant_Refused()
        {
            var f = new Fixture();
            var a = f.Node("A");

            Assert.AreEqual(0, f.State.MoveNodes(new[] { a }, a).Count);
            Assert.AreEqual(0, f.State.MoveNodes(new[] { f.Node("B"), a }, f.Node("A/A1")).Count);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.AreEqual(0, f.Edits.Count);
            Assert.AreEqual(0, f.State.History.UndoCount);
        }

        [TestMethod]
        public void MoveNodes_CheckedNode_ChecksNewAncestors_UndoTogether()
        {
            var f = new Fixture(checkable: true);
            var checkSet = ((CascadeCheckableState)f.State).CheckSet;
            var a1 = f.Node("A/A1");
            var c = f.Node("C");
            checkSet.Check(a1);

            f.State.MoveNodes(new[] { a1 }, c);
            Assert.IsTrue(checkSet.IsChecked(a1));
            Assert.IsTrue(checkSet.IsChecked(c), "勾選的節點，祖先也要勾");

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.IsFalse(checkSet.IsChecked(c), "補勾和移動同一步復原");
            Assert.IsTrue(checkSet.IsChecked(a1));
        }

        [TestMethod]
        public void MoveNodes_AtPosition_WithinSameParentAndAcrossParents_UndoRedoRestoreOrder()
        {
            var f = new Fixture();
            var a = f.Node("A");
            var b = f.Node("B");
            var c = f.Node("C");

            CollectionAssert.AreEqual(new[] { c }, f.State.MoveNodes(new[] { c }, f.Tree.Root, 1).ToArray());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "C", "B" }, f.Paths());

            CollectionAssert.AreEqual(new[] { a }, f.State.MoveNodes(new[] { a }, f.Tree.Root, 3).ToArray());
            CollectionAssert.AreEqual(new[] { "C", "B", "A", "A/A1", "A/A2" }, f.Paths());

            CollectionAssert.AreEqual(new[] { b }, f.State.MoveNodes(new[] { b }, a, 1).ToArray());
            CollectionAssert.AreEqual(new[] { "C", "A", "A/A1", "A/B", "A/A2" }, f.Paths());

            var a1 = f.Node("A/A1");
            var a2 = f.Node("A/A2");
            CollectionAssert.AreEqual(new[] { a1, a2 }, f.State.MoveNodes(new[] { a1, a2 }, a, 2).ToArray());
            CollectionAssert.AreEqual(new[] { "C", "A", "A/B", "A/A1", "A/A2" }, f.Paths());

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "C", "A", "A/A1", "A/B", "A/A2" }, f.Paths());
            Assert.IsNotNull(f.State.Redo());
            CollectionAssert.AreEqual(new[] { "C", "A", "A/B", "A/A1", "A/A2" }, f.Paths());
        }

        [TestMethod]
        public void MoveNodes_AtPosition_NoOpReturnsEmptyWithoutHistoryOrEvent()
        {
            var f = new Fixture();
            var a = f.Node("A");
            var b = f.Node("B");
            var c = f.Node("C");

            Assert.AreEqual(0, f.State.MoveNodes(new[] { a }, f.Tree.Root, 0).Count);
            Assert.AreEqual(0, f.State.MoveNodes(new[] { a }, f.Tree.Root, 1).Count);
            Assert.AreEqual(0, f.State.MoveNodes(new[] { c }, f.Tree.Root, 3).Count);
            Assert.AreEqual(0, f.State.MoveNodes(new[] { a, b }, f.Tree.Root, 0).Count);
            Assert.AreEqual(0, f.State.MoveNodes(new[] { a, b }, f.Tree.Root, 2).Count);

            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.AreEqual(0, f.Edits.Count);
            Assert.AreEqual(0, f.State.History.UndoCount);
        }

        [TestMethod]
        public void MoveNodes_AndPasteNodes_WithFocus_SelectsFocusedNode()
        {
            var f = new Fixture();
            var a1 = f.Node("A/A1");
            var b = f.Node("B");
            var c = f.Node("C");

            f.State.MoveNodes(new[] { a1, b }, c, 0, focus: b);
            Assert.AreSame(b, f.State.SelectedNode);

            var pasted = f.State.PasteNodes(f.Tree.Root, 0, new[] { f.Node("A"), c }, focusSource: b);
            Assert.AreEqual(2, pasted.Count);
            Assert.AreSame(pasted[1].Children[1], f.State.SelectedNode, "焦點落在複本子樹裡對應的 B");

            var pastedTop = f.State.PasteNodes(f.Tree.Root, 0, new[] { f.Node("A"), c }, focusSource: c);
            Assert.AreSame(pastedTop[1], f.State.SelectedNode, "焦點落在第二個貼上的頂層複本");
        }

        [TestMethod]
        public void CutNodes_RemovesLikeDelete_WithCutAction()
        {
            var f = new Fixture();
            var b = f.Node("B");
            var c = f.Node("C");

            Assert.IsTrue(f.State.CutNodes(new[] { b, c }));

            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2" }, f.Paths());
            Assert.AreSame(f.Node("A"), f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Cut, b, c);
        }

        [TestMethod]
        public void DeleteNodes_UnchecksRemovedSubtree_InTheSameUndoStep()
        {
            var f = new Fixture(checkable: true);
            var checkSet = ((CascadeCheckableState)f.State).CheckSet;
            var a = f.Node("A");
            var a1 = f.Node("A/A1");
            checkSet.Check(a1);
            checkSet.Check(f.Node("B"));
            var stepsBefore = f.State.History.UndoCount;

            Assert.IsTrue(f.State.DeleteNodes(new[] { a }));

            Assert.IsFalse(checkSet.IsChecked(a1), "被刪的子孫也取消勾選");
            Assert.IsTrue(checkSet.IsChecked(f.Node("B")), "其他節點不受影響");
            Assert.AreEqual(stepsBefore + 1, f.State.History.UndoCount, "刪除與取消勾選算同一步");

            Assert.IsNotNull(f.State.Undo());
            Assert.AreSame(a, f.Node("A"));
            Assert.IsTrue(checkSet.IsChecked(a1), "復原時勾選一起回來");
        }

        [TestMethod]
        public void UndoRedo_TreeStep_RestoresNodes_SelectsFocus_RaisesEvent()
        {
            var f = new Fixture();
            var b = f.Node("B");
            var c = f.Node("C");
            f.State.DeleteNodes(new[] { b, c });
            f.Edits.Clear();

            var undo = f.State.Undo();

            Assert.IsTrue(undo.TreeChanged);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.AreSame(undo.Focus, f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Undo, b, c);

            f.Edits.Clear();
            var redo = f.State.Redo();

            Assert.IsTrue(redo.TreeChanged);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2" }, f.Paths());
            Assert.AreSame(redo.Focus, f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Redo, b, c);
        }

        [TestMethod]
        public void Undo_CheckOnlyStep_SelectsTarget_WithoutTreeEdited()
        {
            var f = new Fixture(checkable: true);
            var checkSet = ((CascadeCheckableState)f.State).CheckSet;
            var a2 = f.Node("A/A2");
            checkSet.Check(a2);

            var result = f.State.Undo();

            Assert.IsFalse(result.TreeChanged);
            Assert.IsFalse(checkSet.IsChecked(a2));
            Assert.AreSame(a2, f.State.SelectedNode);
            Assert.AreEqual(0, f.Edits.Count);
        }

        [TestMethod]
        public void UndoRedo_NothingToReplay_ReturnsNull()
        {
            var f = new Fixture();

            Assert.IsNull(f.State.Undo());
            Assert.IsNull(f.State.Redo());
            Assert.AreEqual(0, f.Edits.Count);
        }

        [TestMethod]
        public void TreeEdited_RaisedAfterSelectionUpdated()
        {
            var f = new Fixture();
            var order = new List<string>();
            f.State.SelectedPathChanged += (sender, e) => order.Add("SelectedPathChanged");
            f.State.TreeEdited += (sender, e) => order.Add("TreeEdited:" + f.State.SelectedPathText);

            f.State.InsertNode(f.Tree.Root, 0, "N");

            CollectionAssert.AreEqual(new[] { "SelectedPathChanged", "TreeEdited:N" }, order);
        }

        [TestMethod]
        public void GroupNodes_Siblings_InsertsGroupAtFirstPosition_UndoRedoInOneStep()
        {
            var f = new Fixture();
            var b = f.Node("B");
            var c = f.Node("C");

            var group = f.State.GroupNodes(new[] { c, b }, "G");

            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "G", "G/B", "G/C" }, f.Paths());
            Assert.AreSame(group, f.State.SelectedNode);
            f.AssertSingleEdit(CascadeEditAction.Group, group);
            Assert.AreEqual(1, f.State.History.UndoCount);

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.AreEqual(0, f.State.History.UndoCount);

            Assert.IsNotNull(f.State.Redo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "G", "G/B", "G/C" }, f.Paths());
            Assert.AreSame(group, f.State.SelectedNode);
        }

        [TestMethod]
        public void GroupNodes_AcrossParents_UsesCommonAncestorAndFirstBranchPosition()
        {
            var f = new Fixture();

            f.State.GroupNodes(new[] { f.Node("B"), f.Node("A/A1") }, "G");

            CollectionAssert.AreEqual(new[] { "G", "G/A1", "G/B", "A", "A/A2", "C" }, f.Paths());

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.IsNotNull(f.State.Redo());
            CollectionAssert.AreEqual(new[] { "G", "G/A1", "G/B", "A", "A/A2", "C" }, f.Paths());
        }

        [TestMethod]
        public void GroupNodes_SingleNodeAndNestedSiblings_GroupUnderParent()
        {
            var f = new Fixture();

            f.State.GroupNodes(new[] { f.Node("A/A2") }, "G");
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/G", "A/G/A2", "B", "C" }, f.Paths());

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
        }

        [TestMethod]
        public void GroupNodes_SameNamesFromDifferentParents_GetSuffix_AndGroupNameIsUnique()
        {
            var f = new Fixture();
            f.Tree.AddPath(new[] { "B", "A1" });
            f.State.SetTree(f.Tree);

            f.State.GroupNodes(new[] { f.Node("A/A1"), f.Node("B/A1") }, "C");

            CollectionAssert.AreEqual(new[] { "C - 2", "C - 2/A1", "C - 2/A1 - 2", "A", "A/A2", "B", "C" }, f.Paths());
            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "B/A1", "C" }, f.Paths());
        }

        [TestMethod]
        public void GroupNodes_InvalidTargets_ReturnNull_InvalidNameThrows()
        {
            var f = new Fixture();
            var stranger = new MenuTree().AddPath(new[] { "X" });

            Assert.IsNull(f.State.GroupNodes(new MenuNode[0], "G"));
            Assert.IsNull(f.State.GroupNodes(new[] { stranger }, "G"));
            Assert.ThrowsException<System.ArgumentException>(() => f.State.GroupNodes(new[] { f.Node("B") }, " "));
            Assert.AreEqual(0, f.State.History.UndoCount);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
        }

        [TestMethod]
        public void RenamePendingGroup_MergesIntoSameStep_RedoKeepsNewName()
        {
            var f = new Fixture();
            var group = f.State.GroupNodes(new[] { f.Node("B"), f.Node("C") }, "G");

            var renamed = f.State.RenamePendingGroup(group, "Team");

            Assert.AreSame(group, renamed);
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "Team", "Team/B", "Team/C" }, f.Paths());
            Assert.AreEqual(1, f.State.History.UndoCount, "取名不另記一步");

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.IsNotNull(f.State.Redo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "Team", "Team/B", "Team/C" }, f.Paths());
        }

        [TestMethod]
        public void RenamePendingGroup_AfterAnotherStep_IsOrdinaryRename()
        {
            var f = new Fixture();
            var group = f.State.GroupNodes(new[] { f.Node("B") }, "G");
            f.State.InsertNode(f.Tree.Root, 0, "N");

            f.State.RenamePendingGroup(group, "Team");

            Assert.AreEqual(3, f.State.History.UndoCount);
        }

        [TestMethod]
        public void CancelPendingGroup_RestoresTree_AndLeavesNothingToRedo()
        {
            var f = new Fixture();
            var group = f.State.GroupNodes(new[] { f.Node("B"), f.Node("A/A1") }, "G");

            Assert.IsTrue(f.State.CancelPendingGroup(group));

            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.IsFalse(f.State.History.CanRedo);
            Assert.AreEqual(0, f.State.History.UndoCount);
            Assert.IsFalse(f.State.CancelPendingGroup(group), "已經取消，不再有群組可以取消");
        }

        [TestMethod]
        public void GroupNodes_CheckedNode_ChecksGroup_UndoTogether_AndPendingStillFound()
        {
            var f = new Fixture(checkable: true);
            var checkSet = ((CascadeCheckableState)f.State).CheckSet;
            checkSet.Check(f.Node("B"));

            var group = f.State.GroupNodes(new[] { f.Node("B"), f.Node("C") }, "G");

            Assert.IsTrue(checkSet.IsChecked(group), "移入的節點有勾，群組也要勾");
            Assert.AreEqual(2, f.State.History.UndoCount, "勾選一步、群組（含補勾）一步");

            f.State.RenamePendingGroup(group, "Team");
            Assert.AreEqual(2, f.State.History.UndoCount);

            Assert.IsNotNull(f.State.Undo());
            CollectionAssert.AreEqual(new[] { "A", "A/A1", "A/A2", "B", "C" }, f.Paths());
            Assert.IsTrue(checkSet.IsChecked(f.Node("B")));
            Assert.IsFalse(checkSet.IsChecked(group), "補勾和群組同一步復原");
        }

        /// <summary>
        /// 綁著 A &gt; A1、A &gt; A2、B、C 這棵樹的 <see cref="CascadeState"/>，並記下每一次 <see cref="CascadeState.TreeEdited"/>。
        /// </summary>
        private sealed class Fixture
        {
            public Fixture(bool checkable = false)
            {
                Tree = new MenuTree();
                Tree.AddPath(new[] { "A", "A1" });
                Tree.AddPath(new[] { "A", "A2" });
                Tree.AddPath(new[] { "B" });
                Tree.AddPath(new[] { "C" });

                State = checkable ? new CascadeCheckableState() : new CascadeState();
                State.SetTree(Tree);
                State.TreeEdited += (sender, e) => Edits.Add(e);
            }

            public MenuTree Tree { get; }

            public CascadeState State { get; }

            public List<CascadeTreeEditedEventArgs> Edits { get; } = new List<CascadeTreeEditedEventArgs>();

            /// <summary>以 / 分隔的路徑找節點。</summary>
            public MenuNode Node(string path)
            {
                var node = Tree.Root;
                foreach (var name in path.Split('/')) node = node.Children.Single(child => child.Name == name);
                return node;
            }

            /// <summary>樹裡全部節點的路徑，以 / 分隔，依前序排列。</summary>
            public string[] Paths()
            {
                var paths = new List<string>();
                void Walk(MenuNode node, string prefix)
                {
                    foreach (var child in node.Children)
                    {
                        var path = prefix + child.Name;
                        paths.Add(path);
                        Walk(child, path + "/");
                    }
                }

                Walk(Tree.Root, string.Empty);
                return paths.ToArray();
            }

            public void AssertSingleEdit(CascadeEditAction action, params MenuNode[] nodes)
            {
                Assert.AreEqual(1, Edits.Count, "TreeEdited 次數");
                Assert.AreEqual(action, Edits[0].Action);
                CollectionAssert.AreEqual(nodes, Edits[0].Nodes.ToArray());
            }
        }
    }
}