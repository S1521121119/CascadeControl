using CascadeControl.Trees;
using CascadeControl.Views;
using CascadeControl.Views.Diagram;
using CascadeControlTests.Views.Columns;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static CascadeControlTests.Views.Columns.CascadeColumnsViewEditingTests;

namespace CascadeControlTests.Views.Diagram
{
    /// <summary>
    /// <see cref="CascadeDiagramView"/> 的多選：框選、Ctrl 加選與取消（取消父節點時子孫一起取消）、Esc、複製多選。
    /// </summary>
    /// <remarks>Ctrl 無法從測試按住，按下這一步直接呼叫 <c>BeginMarkPress</c>，拖曳與放開走真正的滑鼠事件。</remarks>
    [TestClass]
    public class CascadeDiagramViewMultiSelectTests
    {
        [TestMethod]
        public void ShiftDown_ExtendsRangeToSiblings_ShiftUpShrinks()
        {
            using (var f = new Fixture())
            {
                f.Select("A");
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.AssertMarks("A", "B", "C");
                Assert.AreSame(f.Node("C"), f.View.SelectedNode);

                f.View.PressKey(Keys.Shift | Keys.Up);
                f.AssertMarks("A", "B");
                Assert.AreSame(f.Node("B"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void ShiftDown_DoesNotCrossParent()
        {
            using (var f = new Fixture())
            {
                f.Select("A > A1");
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.AssertMarks("A > A1", "A > A2");
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.AssertMarks("A > A1", "A > A2");
                Assert.AreSame(f.Node("A > A2"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void CtrlDown_MovesFocusOnly_CtrlSpaceToggles()
        {
            using (var f = new Fixture())
            {
                f.Select("A");
                f.View.PressKey(Keys.Control | Keys.Down);
                f.AssertMarks("A");
                Assert.AreSame(f.Node("B"), f.View.SelectedNode);

                Assert.IsTrue(f.Key(Keys.Control | Keys.Space));
                f.AssertMarks("A", "B");
                Assert.IsTrue(f.Key(Keys.Control | Keys.Space));
                f.AssertMarks("A");
            }
        }

        [TestMethod]
        public void CtrlShiftEnd_AddsRangeKeepingMarks()
        {
            using (var f = new Fixture())
            {
                f.Select("A > A1");
                f.CtrlClick("B");
                f.AssertMarks("A > A1", "B");
                f.Select("B");
                f.View.PressKey(Keys.Control | Keys.Shift | Keys.End);
                f.AssertMarks("A > A1", "B", "C");
                Assert.AreSame(f.Node("C"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void ShiftHomeEnd_AndPlainHomeEnd()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                f.View.PressKey(Keys.Shift | Keys.Home);
                f.AssertMarks("A", "B");
                Assert.AreSame(f.Node("A"), f.View.SelectedNode);

                f.View.PressKey(Keys.End);
                f.AssertMarks();
                Assert.AreSame(f.Node("C"), f.View.SelectedNode);

                f.View.PressKey(Keys.Home);
                Assert.AreSame(f.Node("A"), f.View.SelectedNode);

                f.View.PressKey(Keys.Shift | Keys.End);
                f.AssertMarks("A", "B", "C");
            }
        }

        [TestMethod]
        public void PlainArrow_ClearsMarks()
        {
            using (var f = new Fixture())
            {
                f.Select("A");
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.AssertMarks("A", "B");
                f.View.PressKey(Keys.Down);
                f.AssertMarks();
                Assert.AreSame(f.Node("C"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void CtrlClick_MovesAnchor_ShiftStartsFromClickedNode()
        {
            using (var f = new Fixture())
            {
                f.Select("A");
                f.CtrlClick("C");
                f.AssertMarks("A", "C");
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.AssertMarks("B", "C");
                Assert.AreSame(f.Node("B"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void ShiftDown_AnchorNotSibling_StartsFromSelectedNode()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                f.CtrlClick("A > A1");
                f.View.PressKey(Keys.Shift | Keys.Down);
                f.AssertMarks("B", "C");
            }
        }

        [TestMethod]
        public void Escape_ThenShiftDown_ReselectsWithoutMultiSelect()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                Assert.IsTrue(f.Key(Keys.Escape));
                f.View.PressKey(Keys.Shift | Keys.Down);
                Assert.AreSame(f.Node("B"), f.View.SelectedNode);
                f.AssertMarks();
            }
        }

        [TestMethod]
        public void ShiftAndCtrlArrows_AreInputKeys()
        {
            using (var f = new Fixture())
            {
                Assert.IsTrue(f.View.InputKey(Keys.Shift | Keys.Down));
                Assert.IsTrue(f.View.InputKey(Keys.Control | Keys.Shift | Keys.Up));
                Assert.IsTrue(f.View.InputKey(Keys.Shift | Keys.End));
                Assert.IsTrue(f.View.InputKey(Keys.Home));
            }
        }

        [TestMethod]
        public void Escape_ThenArrow_ReselectsLastNode()
        {
            using (var f = new Fixture())
            {
                foreach (var key in new[] { Keys.Up, Keys.Down, Keys.Left, Keys.Right })
                {
                    f.Select("A > A2");
                    Assert.IsTrue(f.Key(Keys.Escape));
                    Assert.IsNull(f.View.SelectedNode);
                    f.View.PressKey(key);
                    Assert.AreSame(f.Node("A > A2"), f.View.SelectedNode, key.ToString());
                }
            }
        }

        [TestMethod]
        public void ClickBlank_ThenArrow_ReselectsLastNode()
        {
            using (var f = new Fixture())
            {
                foreach (var key in new[] { Keys.Up, Keys.Down, Keys.Left, Keys.Right })
                {
                    f.Select("A > A2");
                    f.Click(f.BlankRightOf("A > A1", "A > A2"));
                    Assert.IsNull(f.View.SelectedNode);
                    f.View.PressKey(key);
                    Assert.AreSame(f.Node("A > A2"), f.View.SelectedNode, key.ToString());
                }
            }
        }

        [TestMethod]
        public void Arrow_AfterLastNodeDeleted_FallsBackToFirst()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                Assert.IsTrue(f.Key(Keys.Escape));
                f.Node("B").RemoveFromParent();
                f.View.SetTree(f.Tree);
                f.View.PressKey(Keys.Down);
                Assert.IsNotNull(f.View.SelectedNode);
                Assert.AreNotEqual("B", f.View.SelectedNode.Name);
            }
        }

        [TestMethod]
        public void DragFromBlank_MarksNodesTouchedByBand_NoNodeClick()
        {
            using (var f = new Fixture())
            {
                f.Drag(f.BlankRightOf("A > A1", "A > A2"), f.LeftEdgeBelow("A > A2"), control: false);

                f.AssertMarks("A > A1", "A > A2");
                Assert.AreEqual(1, f.MarkEvents);
                Assert.AreEqual(0, f.Clicks.Count, "框選不觸發 NodeMouseClick");
            }
        }

        [TestMethod]
        public void PlainDragReplaces_CtrlDragAdds()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("B");
                f.Drag(f.BlankRightOf("A > A1", "A > A2"), f.LeftEdgeBelow("A > A2"), control: false);
                f.AssertMarks("A > A1", "A > A2");

                f.CtrlClick("B");
                f.AssertMarks("A > A1", "A > A2", "B");

                f.Drag(f.BlankRightOf("A > A1", "A > A2"), f.LeftEdgeBelow("A > A2"), control: true);
                f.AssertMarks("A > A1", "A > A2", "B");
            }
        }

        [TestMethod]
        public void CtrlClick_TogglesNode_UnmarkingParentAlsoUnmarksMarkedDescendants()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A");
                f.CtrlClick("A > A1");
                f.CtrlClick("A > A2");
                f.CtrlClick("B");
                f.AssertMarks("A", "A > A1", "A > A2", "B");

                f.CtrlClick("A > A2");
                f.AssertMarks("A", "A > A1", "B");

                f.CtrlClick("A");
                f.AssertMarks("B");
                Assert.AreEqual(0, f.Clicks.Count, "Ctrl+點選不觸發 NodeMouseClick");
            }
        }

        [TestMethod]
        public void CtrlClick_WithoutMarks_StartsFromSelectedNode()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                f.CtrlClick("C");
                f.AssertMarks("B", "C");
                Assert.AreSame(f.Node("B"), f.View.SelectedNode, "Ctrl+點選不改選取");

                f.View.ClearMultiSelection();
                f.CtrlClick("B");
                f.AssertMarks();

                f.Drag(f.BlankRightOf("A > A1", "A > A2"), f.LeftEdgeBelow("A > A2"), control: true);
                f.AssertMarks("A > A1", "A > A2", "B");
            }
        }

        [TestMethod]
        public void PlainClickOnNodeOrBlank_ClearsMarks()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("B");
                f.Click(f.Center("C"));
                f.AssertMarks();
                Assert.AreEqual(1, f.Clicks.Count, "一般點選照常觸發 NodeMouseClick");

                f.CtrlClick("B");
                f.Click(f.BlankRightOf("A > A1", "A > A2"));
                f.AssertMarks();
            }
        }

        [TestMethod]
        public void Escape_ClearsMarks_PassesThroughWithoutMarks()
        {
            using (var f = new Fixture())
            {
                Assert.IsFalse(f.Key(Keys.Escape), "沒有多選時 Esc 交給表單");

                f.CtrlClick("B");
                Assert.IsTrue(f.Key(Keys.Escape));
                f.AssertMarks();
            }
        }

        [TestMethod]
        public void Escape_DeselectsNode_UndoReselects_RedoDeselectsAgain()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                Assert.IsTrue(f.Key(Keys.Escape), "有選取時 Esc 取消選取");
                Assert.IsNull(f.View.SelectedNode);
                Assert.IsTrue(f.View.CanUndo);

                Assert.IsTrue(f.View.Undo());
                Assert.AreSame(f.Node("B"), f.View.SelectedNode, "復原選回節點");

                Assert.IsTrue(f.View.Redo());
                Assert.IsNull(f.View.SelectedNode, "重做再取消選取");
                Assert.IsFalse(f.Key(Keys.Escape), "已無選取、無多選時 Esc 交給表單");
            }
        }

        [TestMethod]
        public void ClickOnBlank_DeselectsNode_UndoReselects()
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                f.Click(f.BlankRightOf("A > A1", "A > A2"));
                Assert.IsNull(f.View.SelectedNode);

                Assert.IsTrue(f.View.Undo());
                Assert.AreSame(f.Node("B"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void CtrlPlusAndMinus_ZoomMainAndNumpadKeys()
        {
            using (var f = new Fixture())
            {
                var start = f.View.ZoomPercent;

                Assert.IsTrue(f.Key(Keys.Control | Keys.Oemplus));
                var zoomedIn = f.View.ZoomPercent;
                Assert.IsTrue(zoomedIn > start);

                Assert.IsTrue(f.Key(Keys.Control | Keys.Add));
                Assert.IsTrue(f.View.ZoomPercent > zoomedIn);

                Assert.IsTrue(f.Key(Keys.Control | Keys.OemMinus));
                Assert.IsTrue(f.Key(Keys.Control | Keys.Subtract));
                Assert.AreEqual(start, f.View.ZoomPercent);
            }
        }

        [TestMethod]
        public void CollapsingHidesMarkedChildren_TheyLeaveTheMarks()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A > A1");
                f.CtrlClick("B");

                f.View.SetExpanded(f.Node("A"), false);
                f.AssertMarks("B");
            }
        }

        [TestMethod]
        public void Copy_WithMarks_CopiesTopMostMarkedSubtreesInDiagramOrder() => RunOnSta(() =>
        {
            using (var f = new Fixture())
            {
                f.Select("C");
                f.CtrlClick("B");
                f.CtrlClick("A > A1");
                f.CtrlClick("A");
                f.CtrlClick("C");

                Assert.IsTrue(f.Key(Keys.Control | Keys.C));
                if (!f.View.Copy()) Assert.Inconclusive("剪貼簿被其他程式佔用。");

                var copied = CascadeClipboard.ReadNodes();
                CollectionAssert.AreEqual(new[] { "A", "B" }, copied.Select(node => node.Name).ToArray(), "A1 隨 A 一起複製，不重複");
                CollectionAssert.AreEqual(new[] { "A1", "A2" }, copied[0].Children.Select(node => node.Name).ToArray());
            }
        });

        [TestMethod]
        public void Paste_WithMarks_GoesAfterLastMark_PastedNodesBecomeMarks() => RunOnSta(() =>
        {
            using (var f = new Fixture())
            {
                f.Select("C");
                f.CtrlClick("A > A1");
                f.CtrlClick("B");
                f.CtrlClick("C");
                f.RequireClipboard(f.View.Copy());

                Assert.IsTrue(f.Key(Keys.Control | Keys.V));
                f.AssertShape("A", "A > A1", "A > A2", "B", "A1", "B - 2", "C");
                f.AssertMarks("A1", "B - 2");
                Assert.AreSame(f.Node("A1"), f.View.SelectedNode);
            }
        });

        [TestMethod]
        public void PasteBefore_WithMarks_GoesBeforeFirstMark_SinglePasteClearsMarks() => RunOnSta(() =>
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                f.RequireClipboard(f.View.Copy());

                f.Select("C");
                f.CtrlClick("A > A2");
                f.CtrlClick("C");
                Assert.IsTrue(f.View.Paste(before: true));
                f.AssertShape("A", "A > A1", "A > B", "A > A2", "B", "C");
                f.AssertMarks();
            }
        });

        [TestMethod]
        public void PasteAsChild_WithMarks_OnlyIntoSingleMarkedLeaf() => RunOnSta(() =>
        {
            using (var f = new Fixture())
            {
                f.Select("B");
                f.RequireClipboard(f.View.Copy());

                f.Select("C");
                f.CtrlClick("A > A1");
                f.CtrlClick("B");
                f.CtrlClick("C");
                Assert.IsFalse(f.View.PasteAsChild(), "多選兩個節點時不知道要貼進哪一個");

                f.CtrlClick("B");
                Assert.IsTrue(f.View.PasteAsChild());
                f.AssertShape("A", "A > A1", "A > A1 > B", "A > A2", "B", "C");
            }
        });

        [TestMethod]
        public void DragMarkedNodesOntoChildZone_MovesThemUnderIt_StaysMarked()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A > A1");
                f.CtrlClick("B");
                var a1 = f.Node("A > A1");
                var cChild = f.ChildZoneCenter("C");

                f.View.Down(f.Center("A > A1"));
                f.View.DragTo(cChild);
                f.AssertShape("A", "A > A1", "A > A2", "B", "C");

                f.View.Up(cChild);
                f.AssertShape("A", "A > A2", "C", "C > A1", "C > B");
                Assert.AreSame(a1, f.View.SelectedNode);
                f.AssertMarks("C > A1", "C > B");
                Assert.AreEqual(0, f.Clicks.Count, "拖曳不觸發 NodeMouseClick");
            }
        }

        [TestMethod]
        public void DragUnmarkedNode_MovesOnlyIt()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A > A1");
                var b = f.Node("B");
                var cChild = f.ChildZoneCenter("C");

                f.View.Down(f.Center("B"));
                f.View.DragTo(cChild);
                f.View.Up(cChild);

                f.AssertShape("A", "A > A1", "A > A2", "C", "C > B");
                Assert.AreSame(b, f.View.SelectedNode);
                f.AssertMarks();
                Assert.AreEqual(0, f.Clicks.Count, "拖曳不觸發 NodeMouseClick");
            }
        }

        [TestMethod]
        public void PressOnUnmarkedNodeWithoutDragging_IsPlainClick()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A > A1");
                var b = f.Center("B");

                f.View.Down(b);
                f.View.Up(b);

                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
                f.AssertMarks();
                Assert.AreEqual(1, f.Clicks.Count);
            }
        }

        [TestMethod]
        public void EscapeWhileDragging_CancelsMove_ReleaseIsNotAClick()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A > A1");
                f.CtrlClick("B");
                var cChild = f.ChildZoneCenter("C");

                f.View.Down(f.Center("A > A1"));
                f.View.DragTo(cChild);
                Assert.IsTrue(f.Key(Keys.Escape));
                f.View.Up(cChild);

                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
                f.AssertMarks("A > A1", "B");
                Assert.AreEqual(0, f.Clicks.Count);
            }
        }

        [TestMethod]
        public void DropOnMovedNodeOrBlank_ChangesNothing()
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A");
                f.CtrlClick("B");
                var a1 = f.Center("A > A1");
                var blank = f.BlankRightOf("A > A1", "A > A2");

                f.View.Down(f.Center("B"));
                f.View.DragTo(a1);
                f.View.Up(a1);

                f.View.Down(f.Center("B"));
                f.View.DragTo(blank);
                f.View.Up(blank);

                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
            }
        }

        [TestMethod]
        public void ReadOnly_PressOnMarkedNodeIsPlainClick()
        {
            using (var f = new Fixture())
            {
                f.View.ReadOnly = true;
                f.CtrlClick("B");
                var c = f.Center("C");

                f.View.Down(f.Center("B"));
                f.View.DragTo(c);
                f.View.Up(c);

                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
                f.AssertMarks();
            }
        }

        [TestMethod]
        public void Cut_WithMarksFromDifferentParents_StagesUntilPasted_ThenMovesAll() => RunOnSta(() =>
        {
            using (var f = new Fixture())
            {
                f.CtrlClick("A > A1");
                f.CtrlClick("B");

                Assert.IsTrue(f.Key(Keys.Control | Keys.X));
                f.RequireClipboard(CascadeClipboard.ContainsNodes());

                // 剪下當下不先刪除，清空多選並放進剪貼簿。
                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
                f.AssertMarks();
                CollectionAssert.AreEqual(new[] { "A1", "B" }, CascadeClipboard.ReadNodes().Select(node => node.Name).ToArray());

                // 真正貼上時才從各自原父節點移除並搬移到目標。
                f.Select("C");
                Assert.IsTrue(f.Key(Keys.Control | Keys.Alt | Keys.V));
                f.AssertShape("A", "A > A2", "C", "C > A1", "C > B");
                f.AssertMarks("C > A1", "C > B");
            }
        });

        [TestMethod]
        public void CtrlMidDrag_CopiesSingleAndMultiSelectedNodes_UndoRemovesCopy()
        {
            using (var f = new Fixture())
            {
                var cChild = f.ChildZoneCenter("C");
                f.View.Down(f.Center("B"));
                f.View.DragTo(cChild);
                f.View.PressCtrlKey(true);
                f.View.Up(cChild);
                f.View.ControlDown = false;

                f.AssertShape("A", "A > A1", "A > A2", "B", "C", "C > B");
                Assert.AreSame(f.Node("C > B"), f.View.SelectedNode);
                Assert.IsTrue(f.View.Undo());
                f.AssertShape("A", "A > A1", "A > A2", "B", "C");

                f.View.State.ClearSelection();
                f.CtrlClick("A > A1");
                f.CtrlClick("B");
                f.AssertMarks("A > A1", "B");
                f.View.Down(f.Center("B"));
                f.View.DragTo(cChild);
                f.View.PressCtrlKey(true);
                f.View.Up(cChild);
                f.View.ControlDown = false;

                f.AssertShape("A", "A > A1", "A > A2", "B", "C", "C > A1", "C > B");
                Assert.AreSame(f.Node("C > B"), f.View.SelectedNode, "多選複製後選取被按住節點的複本");
                f.AssertMarks("C > A1", "C > B");
                Assert.IsTrue(f.View.Undo());
                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
            }
        }

        [TestMethod]
        public void CtrlDragStartedOnNode_CopiesNode_ReleaseCtrlMidDragSwitchesToMove()
        {
            using (var f = new Fixture())
            {
                var cChild = f.ChildZoneCenter("C");
                f.View.Down(f.Center("B"), control: true);
                f.View.DragTo(cChild);
                f.View.Up(cChild);
                f.View.ControlDown = false;

                f.AssertShape("A", "A > A1", "A > A2", "B", "C", "C > B");
                Assert.AreSame(f.Node("C > B"), f.View.SelectedNode);
                Assert.AreEqual(0, f.Clicks.Count);

                var b = f.Node("B");
                var target = f.ChildZoneCenter("A");
                f.View.Down(f.Center("B"), control: true);
                f.View.DragTo(target);
                f.View.PressCtrlKey(false);
                f.View.Up(target);

                f.AssertShape("A", "A > A1", "A > A2", "A > B", "C", "C > B");
                Assert.AreSame(b, f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void DragBetweenSiblings_InsertsAtSiblingIndex_TopLevelCrossParentEdgesAndCopy()
        {
            using (var f = new Fixture())
            {
                var aBounds = f.BoundsOf("A");
                var bBounds = f.BoundsOf("B");
                var betweenAB = new Point(bBounds.Left + (bBounds.Width / 2), (aBounds.Bottom + bBounds.Top) / 2);

                f.View.Down(f.Center("C"));
                f.View.DragTo(betweenAB);
                f.View.Up(betweenAB);
                f.AssertShape("A", "A > A1", "A > A2", "C", "B");

                var beforeA = f.AboveZoneCenter("A");
                f.View.Down(f.Center("B"));
                f.View.DragTo(beforeA);
                f.View.Up(beforeA);
                f.AssertShape("B", "A", "A > A1", "A > A2", "C");

                var afterC = f.BelowZoneCenter("C");
                f.View.Down(f.Center("B"));
                f.View.DragTo(afterC);
                f.View.Up(afterC);
                f.AssertShape("A", "A > A1", "A > A2", "C", "B");

                var a1Bounds = f.BoundsOf("A > A1");
                var a2Bounds = f.BoundsOf("A > A2");
                var betweenA1A2 = new Point(a1Bounds.Left + (a1Bounds.Width / 2), (a1Bounds.Bottom + a2Bounds.Top) / 2);
                f.View.Down(f.Center("B"));
                f.View.DragTo(betweenA1A2);
                f.View.Up(betweenA1A2);
                f.AssertShape("A", "A > A1", "A > B", "A > A2", "C");

                a1Bounds = f.BoundsOf("A > A1");
                var belowA1 = f.BelowZoneCenter("A > A1");
                f.View.Down(f.Center("A > A1"), control: true);
                f.View.DragTo(new Point(a1Bounds.Left + (a1Bounds.Width / 2), a1Bounds.Bottom - 1));
                f.View.DragTo(belowA1);
                f.View.Up(belowA1);
                f.View.ControlDown = false;
                f.AssertShape("A", "A > A1", "A > A1 - 2", "A > B", "A > A2", "C");
                Assert.AreSame(f.Node("A > A1 - 2"), f.View.SelectedNode);
            }
        }

        [TestMethod]
        public void DragSiblingToSameSlot_IsNoOpWithoutHistory()
        {
            using (var f = new Fixture())
            {
                var bBounds = f.BoundsOf("B");
                var cBounds = f.BoundsOf("C");
                var betweenBC = new Point(bBounds.Left + (bBounds.Width / 2), (bBounds.Bottom + cBounds.Top) / 2);

                f.View.Down(f.Center("B"));
                f.View.DragTo(betweenBC);
                f.View.Up(betweenBC);

                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
                Assert.AreEqual(0, f.View.State.History.UndoCount);
            }
        }

        [TestMethod]
        public void DragMarksPressedNodeDuringDrag_AndSelectsPressedNodeAfterMoveOrCancel()
        {
            using (var f = new Fixture())
            {
                f.Select("A");
                var b = f.Node("B");
                var blank = f.BlankRightOf("A > A1", "A > A2");

                f.View.Down(f.Center("B"));
                f.View.DragTo(blank);
                Assert.AreSame(b, f.View.SelectedNode, "拖曳開始即選取被按住的節點");
                f.View.Up(blank);
                Assert.AreSame(b, f.View.SelectedNode);

                f.CtrlClick("A > A1");
                f.AssertMarks("A > A1", "B");
                f.Select("A > A1");
                var cChild = f.ChildZoneCenter("C");
                f.View.Down(f.Center("B"));
                f.View.DragTo(cChild);
                Assert.AreSame(b, f.View.SelectedNode, "多選拖曳中標示被按住的節點 B");
                f.View.Up(cChild);

                f.AssertShape("A", "A > A2", "C", "C > A1", "C > B");
                Assert.AreSame(b, f.View.SelectedNode, "多選移動完成後仍選取被按住的節點 B");
                f.AssertMarks("C > A1", "C > B");
            }
        }

        [TestMethod]
        public void DragOntoNodeInterior_DoesNotDrop_ShowsExternalDropZonesWithExpectedSizes()
        {
            using (var f = new Fixture())
            {
                var cCenter = f.Center("C");
                var cBounds = f.BoundsOf("C");

                f.View.Down(f.Center("A > A1"));
                f.View.DragTo(cCenter);

                Assert.AreSame(f.Node("C"), f.View.DragFocusNode, "應鎖定離滑鼠最近的節點 C");
                var zones = f.View.DragDropZones;
                CollectionAssert.AreEquivalent(
                    new[]
                    {
                        CascadeDiagramView.DropZoneSlot.SiblingBefore,
                        CascadeDiagramView.DropZoneSlot.SiblingAfter,
                        CascadeDiagramView.DropZoneSlot.AsChild,
                    },
                    zones.Select(zone => zone.Slot).ToArray());

                var topZone = f.View.ToClientRectangleF(zones.Single(zone => zone.Slot == CascadeDiagramView.DropZoneSlot.SiblingBefore).Bounds);
                var bottomZone = f.View.ToClientRectangleF(zones.Single(zone => zone.Slot == CascadeDiagramView.DropZoneSlot.SiblingAfter).Bounds);
                var rightZone = f.View.ToClientRectangleF(zones.Single(zone => zone.Slot == CascadeDiagramView.DropZoneSlot.AsChild).Bounds);

                Assert.IsTrue(topZone.Bottom <= cBounds.Top, "上緣兄弟區塊應在節點上方之外");
                Assert.AreEqual(cBounds.Width, topZone.Width, 2f);
                Assert.AreEqual(cBounds.Height * 0.75f, topZone.Height, 2f);

                Assert.IsTrue(bottomZone.Top >= cBounds.Bottom, "下緣兄弟區塊應在節點下方之外");
                Assert.AreEqual(cBounds.Width, bottomZone.Width, 2f);
                Assert.AreEqual(cBounds.Height * 0.75f, bottomZone.Height, 2f);

                Assert.IsTrue(rightZone.Left >= cBounds.Right, "右方子節點區塊應在節點右側之外");
                Assert.AreEqual(cBounds.Height, rightZone.Width, 2f);
                Assert.AreEqual(cBounds.Height, rightZone.Height, 2f);

                // 確認繪製虛線區塊與圓形加號不會拋例外且確實在右側區塊有畫出非背景像素。
                using (var bitmap = new Bitmap(f.View.Width, f.View.Height))
                {
                    f.View.DrawToBitmap(bitmap, new Rectangle(Point.Empty, f.View.Size));
                    var hasNonWhite = false;
                    var left = Math.Max(0, (int)Math.Floor(rightZone.Left));
                    var right = Math.Min(bitmap.Width - 1, (int)Math.Ceiling(rightZone.Right));
                    var top = Math.Max(0, (int)Math.Floor(rightZone.Top));
                    var bottom = Math.Min(bitmap.Height - 1, (int)Math.Ceiling(rightZone.Bottom));
                    for (var y = top; y <= bottom && !hasNonWhite; y++)
                    {
                        for (var x = left; x <= right; x++)
                        {
                            var pixel = bitmap.GetPixel(x, y);
                            if (pixel.R != 255 || pixel.G != 255 || pixel.B != 255)
                            {
                                hasNonWhite = true;
                                break;
                            }
                        }
                    }

                    Assert.IsTrue(hasNonWhite, "右方子節點區塊應繪出虛線框與圓形加號");
                }

                // 放開在節點內部（不在任何外圍區塊內）不應移動節點。
                f.View.Up(cCenter);
                f.AssertShape("A", "A > A1", "A > A2", "B", "C");
                Assert.IsNull(f.View.DragFocusNode);
            }
        }

        [TestMethod]
        public void DragNearNode_HidesNoOpZoneInMoveMode_AndKeepsDisplayedZoneStickyAcrossAdjacentNode()
        {
            using (var f = new Fixture())
            {
                // B 緊接在 C 上方，移動 B 到 C 時，C 上緣是原地無效槽位不顯示；按住 Ctrl 複製時才顯示。
                var cCenter = f.Center("C");
                f.View.Down(f.Center("B"));
                f.View.DragTo(cCenter);
                Assert.AreSame(f.Node("C"), f.View.DragFocusNode);
                CollectionAssert.AreEquivalent(
                    new[] { CascadeDiagramView.DropZoneSlot.SiblingAfter, CascadeDiagramView.DropZoneSlot.AsChild },
                    f.View.DragDropZones.Select(zone => zone.Slot).ToArray());

                f.View.PressCtrlKey(true);
                CollectionAssert.AreEquivalent(
                    new[]
                    {
                        CascadeDiagramView.DropZoneSlot.SiblingBefore,
                        CascadeDiagramView.DropZoneSlot.SiblingAfter,
                        CascadeDiagramView.DropZoneSlot.AsChild,
                    },
                    f.View.DragDropZones.Select(zone => zone.Slot).ToArray());
                f.View.PressCtrlKey(false);
                f.View.Up(cCenter);
                f.AssertShape("A", "A > A1", "A > A2", "B", "C");

                // 拖曳 C 先停在 A > A2 上顯示其外圍區塊，再移進 A > A2 上緣區塊（與 A > A1 重疊）放開，應成功插在 A > A2 之前。
                var a2Center = f.Center("A > A2");
                f.View.Down(f.Center("C"));
                f.View.DragTo(a2Center);
                Assert.AreSame(f.Node("A > A2"), f.View.DragFocusNode);

                var topZone = f.View.ToClientRectangleF(
                    f.View.DragDropZones.Single(zone => zone.Slot == CascadeDiagramView.DropZoneSlot.SiblingBefore).Bounds);
                var topCenter = new Point((int)Math.Round(topZone.X + (topZone.Width / 2f)), (int)Math.Round(topZone.Y + (topZone.Height / 2f)));
                f.View.DragTo(topCenter);
                Assert.AreSame(f.Node("A > A2"), f.View.DragFocusNode);
                f.View.Up(topCenter);

                f.AssertShape("A", "A > A1", "A > C", "A > A2", "B");
            }
        }

        [TestMethod]
        public void DragPreview_ClearsExternalDropZones_AndRestoresNormalSpacingOnDrop()
        {
            using (var view = new ProbeView { ReadOnly = false, Size = new Size(600, 500) })
            {
                var tree = new MenuTree();
                tree.ExpandAndAddPaths("Root", "Item 01|Item 02|Item 03|Item 04|Item 05");
                view.SetTree(tree);
                var root = tree.Root.Children[0];
                view.SetExpanded(root, true);

                MenuNode Item(string name) => root.Children.Single(node => node.Name == name);
                RectangleF ClientBounds(MenuNode node)
                {
                    var imgNode = view.DragPreview != null
                        ? view.DragPreview.Nodes.First(n => !n.IsGhost && ReferenceEquals(n.Node, node))
                        : null;
                    if (imgNode != null)
                    {
                        var previewOffset = view.DragPreviewOffset;
                        return view.ToClientRectangleF(new RectangleF(imgNode.Bounds.X + previewOffset.X, imgNode.Bounds.Y + previewOffset.Y, imgNode.Bounds.Width, imgNode.Bounds.Height));
                    }

                    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
                    for (var y = 0; y < view.Height; y++)
                    {
                        for (var x = 0; x < view.Width; x++)
                        {
                            if (!ReferenceEquals(view.GetNodeAt(new Point(x, y)), node)) continue;
                            left = Math.Min(left, x);
                            top = Math.Min(top, y);
                            right = Math.Max(right, x + 1);
                            bottom = Math.Max(bottom, y + 1);
                        }
                    }

                    return RectangleF.FromLTRB(left, top, right, bottom);
                }

                Point CenterOf(RectangleF r) => new Point((int)Math.Round(r.X + (r.Width / 2f)), (int)Math.Round(r.Y + (r.Height / 2f)));

                var item03Before = ClientBounds(Item("Item 03"));
                var item04Before = ClientBounds(Item("Item 04"));
                var item05Before = ClientBounds(Item("Item 05"));
                var normalGap = item04Before.Top - item03Before.Bottom;

                // 多選 Item 04 與 Item 05，拖到 Item 03 上緣插入區塊。
                view.MouseDownUp(CenterOf(item04Before), control: true, dragTo: null);
                view.MouseDownUp(CenterOf(item05Before), control: true, dragTo: null);

                view.Down(CenterOf(item04Before));
                view.DragTo(CenterOf(item03Before));
                Assert.AreSame(Item("Item 03"), view.DragFocusNode);

                var topZone = view.DragDropZones.Single(zone => zone.Slot == CascadeDiagramView.DropZoneSlot.SiblingBefore);
                var topZoneClient = view.ToClientRectangleF(topZone.Bounds);
                var dropPoint = CenterOf(topZoneClient);
                view.DragTo(dropPoint);

                var preview = view.DragPreview;
                Assert.IsNotNull(preview, "進入上緣區塊後應產生預覽圖");
                var offset = view.DragPreviewOffset;

                foreach (var previewNode in preview.Nodes)
                {
                    var shifted = new RectangleF(
                        previewNode.Bounds.X + offset.X,
                        previewNode.Bounds.Y + offset.Y,
                        previewNode.Bounds.Width,
                        previewNode.Bounds.Height);
                    foreach (var zone in view.DragDropZones)
                    {
                        Assert.IsFalse(
                            shifted.IntersectsWith(zone.Bounds),
                            $"預覽節點 {previewNode.Node.Name} (ghost={previewNode.IsGhost}) 不應與 {zone.Slot} 虛線區塊重疊");
                    }
                }

                var ghost05 = preview.Nodes.Single(n => n.IsGhost && ReferenceEquals(n.Node, Item("Item 05")));
                Assert.IsTrue(ghost05.Bounds.Bottom + offset.Y < topZone.Bounds.Top, "預覽中的 Item 05 應完全閃開 Item 03 上緣虛線區塊");

                // 放開後移到正確順序並恢復正常列距。
                view.Up(dropPoint);
                CollectionAssert.AreEqual(
                    new[] { "Item 01", "Item 02", "Item 04", "Item 05", "Item 03" },
                    root.Children.Select(node => node.Name).ToArray());

                var item05After = ClientBounds(Item("Item 05"));
                var item03After = ClientBounds(Item("Item 03"));
                Assert.AreEqual(normalGap, item03After.Top - item05After.Bottom, 2f, "放開後應恢復原本的節點間距");
            }
        }

        private sealed class ProbeView : CascadeDiagramView
        {
            public bool ControlDown { get; set; }

            internal override bool IsControlKeyDown => ControlDown;

            public void Down(Point location, bool control = false)
            {
                ControlDown = control;
                BeginMarkPress(location, control);
            }

            public void PressKey(Keys key) => OnKeyDown(new KeyEventArgs(key));

            public bool InputKey(Keys key) => IsInputKey(key);

            public void DragTo(Point location) => OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, location.X, location.Y, 0));

            public void PressCtrlKey(bool down)
            {
                ControlDown = down;
                var args = new KeyEventArgs(Keys.ControlKey | (down ? Keys.Control : Keys.None));
                if (down) OnKeyDown(args);
                else OnKeyUp(args);
            }

            public void Up(Point location)
            {
                var args = new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0);
                OnMouseClick(args);
                OnMouseUp(args);
            }

            public void MouseDownUp(Point location, bool control, Point? dragTo)
            {
                ControlDown = control;
                BeginMarkPress(location, control);
                if (dragTo.HasValue) OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, dragTo.Value.X, dragTo.Value.Y, 0));

                var up = dragTo ?? location;
                var args = new MouseEventArgs(MouseButtons.Left, 1, up.X, up.Y, 0);
                OnMouseClick(args);
                OnMouseUp(args);
                ControlDown = false;
            }
        }

        [TestMethod]
        public void SelectAll_MarksEveryDrawnNode_SkipsCollapsedChildren()
        {
            using (var f = new Fixture())
            {
                f.View.SelectAll();
                f.AssertMarks("A", "A > A1", "A > A2", "B", "C");
                Assert.AreEqual(1, f.MarkEvents);

                f.View.ClearMultiSelection();
                f.View.SetExpanded(f.Node("A"), false);
                f.View.SelectAll();
                f.AssertMarks("A", "B", "C");
            }
        }

        [TestMethod]
        public void ZoomFactor_ScalesDrawing_HitTestingFollows()
        {
            using (var f = new Fixture())
            {
                var normal = f.BoundsOf("B");
                var normalWidth = f.View.Image.Width;
                var normalOffsetY = Math.Max(0, (int)Math.Floor((f.View.ClientSize.Height - f.View.Image.Height) / 2f));
                var normalImageTop = normal.Top - normalOffsetY;

                f.View.ZoomFactor = 2f;

                var zoomed = f.BoundsOf("B");
                var zoomedOffsetY = Math.Max(0, (int)Math.Floor((f.View.ClientSize.Height - f.View.Image.Height) / 2f));
                Assert.AreEqual(normal.Width * 2, zoomed.Width, 2);
                Assert.AreEqual(normal.Height * 2, zoomed.Height, 2);
                Assert.AreEqual(normalWidth * 2, f.View.Image.Width, 2);
                Assert.AreEqual(normal.Left * 2, zoomed.Left, 2);
                Assert.AreEqual((normalImageTop * 2) + zoomedOffsetY, zoomed.Top, 2);
                Assert.AreSame(f.Node("B"), f.View.GetNodeAt(new Point(zoomed.Left + 1, zoomed.Top + 1)));
            }
        }

        [TestMethod]
        public void SpaceStarAndSlash_ApplyToAllMultiSelectedNodes()
        {
            using (var f = new Fixture())
            {
                f.Tree.ExpandAndAddPaths("B", "B1");
                f.Tree.ExpandAndAddPaths("C", "C1");
                f.View.Redraw();
                f.View.SetExpanded(f.Node("A"), false);
                f.View.SetExpanded(f.Node("B"), false);
                f.View.SetExpanded(f.Node("C"), false);
                f.Select("A");
                f.CtrlClick("B");
                f.AssertMarks("A", "B");

                f.View.PressKey(Keys.Space);
                Assert.IsTrue(f.View.IsExpanded(f.Node("A")));
                Assert.IsTrue(f.View.IsExpanded(f.Node("B")));
                Assert.IsFalse(f.View.IsExpanded(f.Node("C")), "沒多選的節點不受影響");

                f.View.PressKey(Keys.Space);
                Assert.IsFalse(f.View.IsExpanded(f.Node("A")));
                Assert.IsFalse(f.View.IsExpanded(f.Node("B")));

                f.View.PressKey(Keys.Multiply);
                Assert.IsTrue(f.View.IsExpanded(f.Node("A")));
                Assert.IsTrue(f.View.IsExpanded(f.Node("B")));
                Assert.IsFalse(f.View.IsExpanded(f.Node("C")));

                f.View.PressKey(Keys.Divide);
                Assert.IsFalse(f.View.IsExpanded(f.Node("A")));
                Assert.IsFalse(f.View.IsExpanded(f.Node("B")));
            }
        }

        [TestMethod]
        public void ZoomInOut_StepsAndKeepsViewCenterAnchor()
        {
            using (var f = new Fixture())
            {
                Assert.AreEqual(100, f.View.ZoomPercent);
                f.View.ZoomIn();
                Assert.AreEqual(110, f.View.ZoomPercent);
                f.View.ZoomOut();
                f.View.ZoomOut();
                Assert.AreEqual(90, f.View.ZoomPercent);
                f.View.ResetZoom();
                Assert.AreEqual(100, f.View.ZoomPercent);

                for (var i = 0; i < 30; i++) f.View.ZoomOut();
                Assert.AreEqual(20, f.View.ZoomPercent);
                for (var i = 0; i < 30; i++) f.View.ZoomIn();
                Assert.AreEqual(500, f.View.ZoomPercent);
            }
        }

        [TestMethod]
        public void FitToWindow_ShrinksLargeImageIntoClient()
        {
            using (var f = new Fixture())
            {
                f.View.ZoomFactor = 4f;
                f.View.Size = new Size(300, 120);
                f.View.FitToWindow();

                Assert.IsTrue(f.View.ZoomPercent < 400);
                Assert.IsTrue(f.View.Image.Width <= f.View.ClientSize.Width + 1);
                Assert.IsTrue(f.View.Image.Height <= f.View.ClientSize.Height + 1);
            }
        }

        [TestMethod]
        public void ZoomFactor_RejectsNonPositive()
        {
            using (var view = new CascadeDiagramView())
            {
                foreach (var value in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                    Assert.ThrowsException<ArgumentOutOfRangeException>(() => view.ZoomFactor = value, value.ToString());

                Assert.AreEqual(1f, view.ZoomFactor);
            }
        }

        private sealed class Fixture : IDisposable
        {
            public Fixture()
            {
                Tree.ExpandAndAddPaths("A", "A1|A2");
                Tree.AddPath(new[] { "B" });
                Tree.AddPath(new[] { "C" });

                View.ReadOnly = false;
                View.Size = new Size(600, 400);
                View.SetTree(Tree);
                View.SetExpanded(Node("A"), true);
                View.MultiSelectionChanged += (sender, e) => MarkEvents++;
                View.NodeMouseClick += (sender, e) => Clicks.Add(e);
            }

            public MenuTree Tree { get; } = new MenuTree();

            public ProbeView View { get; } = new ProbeView();

            public int MarkEvents { get; private set; }

            public List<CascadeNodeMouseEventArgs> Clicks { get; } = new List<CascadeNodeMouseEventArgs>();

            public MenuNode Node(string fullPathText) => Walk(Tree.Root).Single(node => node.FullPathText == fullPathText);

            public void AssertShape(params string[] expected) =>
                Assert.AreEqual(string.Join(" / ", expected), string.Join(" / ", Walk(Tree.Root).Select(node => node.FullPathText)));

            public void RequireClipboard(bool succeeded)
            {
                if (!succeeded) Assert.Inconclusive("剪貼簿被其他程式佔用。");
            }

            public void Select(string fullPathText) => Assert.IsTrue(View.TrySelectNode(Node(fullPathText)));

            public bool Key(Keys keys) => ViewHost.SendCmdKey(View, keys);

            public void CtrlClick(string fullPathText) => View.MouseDownUp(Center(fullPathText), control: true, dragTo: null);

            public void Click(Point location) => View.MouseDownUp(location, control: false, dragTo: null);

            public void Drag(Point from, Point to, bool control) => View.MouseDownUp(from, control, to);

            public void AssertMarks(params string[] expected) =>
                Assert.AreEqual(string.Join(" / ", expected), string.Join(" / ", View.MultiSelectedNodes.Select(node => node.FullPathText)));

            public Point Center(string fullPathText)
            {
                var b = Bounds(fullPathText);
                return new Point(b.Left + (b.Width / 2), b.Top + (b.Height / 2));
            }

            public Point ChildZoneCenter(string fullPathText)
            {
                var b = Bounds(fullPathText);
                return new Point(b.Right + 2 + (b.Height / 2), b.Top + (b.Height / 2));
            }

            public Point AboveZoneCenter(string fullPathText)
            {
                var b = Bounds(fullPathText);
                return new Point(b.Left + (b.Width / 2), b.Top - 2 - ((b.Height * 3) / 8));
            }

            public Point BelowZoneCenter(string fullPathText)
            {
                var b = Bounds(fullPathText);
                return new Point(b.Left + (b.Width / 2), b.Bottom + 2 + ((b.Height * 3) / 8));
            }

            // 兩個上下相鄰的葉節點右邊的空白處，高度在第一個上方一點。
            public Point BlankRightOf(string upper, string lower)
            {
                var top = Bounds(upper);
                var point = new Point(Math.Max(top.Right, Bounds(lower).Right) + 6, top.Top - 3);
                Assert.IsNull(View.GetNodeAt(point), "起點要在空白處");
                return point;
            }

            public Point LeftEdgeBelow(string fullPathText)
            {
                var b = Bounds(fullPathText);
                return new Point(b.Left + 4, b.Bottom + 3);
            }

            // 逐點用 GetNodeAt 找出節點方塊的範圍。
            public Rectangle BoundsOf(string fullPathText) => Bounds(fullPathText);

            private Rectangle Bounds(string fullPathText)
            {
                var node = Node(fullPathText);
                int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
                for (var y = 0; y < 400; y++)
                {
                    for (var x = 0; x < 600; x++)
                    {
                        if (!ReferenceEquals(View.GetNodeAt(new Point(x, y)), node)) continue;
                        left = Math.Min(left, x);
                        top = Math.Min(top, y);
                        right = Math.Max(right, x + 1);
                        bottom = Math.Max(bottom, y + 1);
                    }
                }

                Assert.IsTrue(left <= right, $"{fullPathText} 沒有畫在圖上");
                return Rectangle.FromLTRB(left, top, right, bottom);
            }

            public void Dispose() => View.Dispose();

            private static IEnumerable<MenuNode> Walk(MenuNode node) =>
                node.Children.SelectMany(child => new[] { child }.Concat(Walk(child)));
        }
    }
}