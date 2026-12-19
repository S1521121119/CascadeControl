using CascadeControl.Trees;
using CascadeControl.Trees.Csv;
using CascadeControl.Trees.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace CascadeControlTests.Trees.Text
{
    [TestClass]
    public class MenuTreeTextTests
    {
        private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines) + Environment.NewLine;

        private static MenuTree Parse(string csv)
        {
            var tree = MenuTreeCsvText.Parse(csv, out IList<string> warnings);
            Assert.AreEqual(0, warnings.Count, string.Join(Environment.NewLine, warnings));
            return tree;
        }

        [TestMethod]
        public void Format_DrawsBranchesAndContinuationLines()
        {
            var tree = Parse(Lines(
                "Level1,Level2,Level3,Level4",
                "Device,Motor,Axis X,Home",
                "Device,Motor,Axis X,Jog",
                "Device,Motor,Axis Y,",
                "Device,Info,Version,"));

            var expected = Lines(
                "Device",
                "├─ Motor",
                "│  ├─ Axis X",
                "│  │  ├─ Home",
                "│  │  └─ Jog",
                "│  └─ Axis Y",
                "└─ Info",
                "   └─ Version");

            Assert.AreEqual(expected, MenuTreeText.Format(tree));
        }

        [TestMethod]
        public void Format_EachTopLevelNodeStartsAtLineStart()
        {
            var tree = Parse(Lines("A,B", "C"));

            Assert.AreEqual(Lines("A", "└─ B", "C"), MenuTreeText.Format(tree));
        }

        [TestMethod]
        public void Format_EmptyTree_ReturnsEmptyString()
        {
            Assert.AreEqual(string.Empty, MenuTreeText.Format(new MenuTree()));
        }

        [TestMethod]
        public void Format_Node_StartsFromThatNode()
        {
            var tree = Parse(Lines("A,B,C", "A,B,D", "A,E"));
            tree.TopLevelNodes[0].TryGetChild("B", out MenuNode b);

            Assert.AreEqual(Lines("B", "├─ C", "└─ D"), MenuTreeText.Format(b));
            Assert.AreEqual(MenuTreeText.Format(tree), MenuTreeText.Format(tree.Root));
        }

        [TestMethod]
        public void Format_Null_Throws()
        {
            Assert.ThrowsException<ArgumentNullException>(() => MenuTreeText.Format((MenuTree)null));
            Assert.ThrowsException<ArgumentNullException>(() => MenuTreeText.Format((MenuNode)null));
        }
    }
}