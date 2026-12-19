using System;
using System.Collections.Generic;
using System.Text;

namespace CascadeControl.Trees.Text
{
    /// <summary>
    /// 把選單樹轉成樹狀文字，例如：
    /// <code>
    /// Device
    /// ├─ Motor
    /// │  └─ Axis X
    /// └─ Info
    /// </code>
    /// </summary>
    /// <remarks>只輸出不解析；要讀回樹請用 <see cref="Csv.MenuTreeCsvText"/>。</remarks>
    public static class MenuTreeText
    {
        /// <summary>非最後一個子節點的連接線。</summary>
        public const string BRANCH = "├─ ";

        /// <summary>最後一個子節點的連接線。</summary>
        public const string LAST_BRANCH = "└─ ";

        /// <summary>上層後面還有兄弟節點時的縮排。</summary>
        public const string VERTICAL = "│  ";

        /// <summary>上層是最後一個兄弟節點時的縮排。</summary>
        public const string SPACE = "   ";

        /// <summary>
        /// 把整棵樹轉成文字，每個第一層節點從行首開始。
        /// </summary>
        /// <param name="tree">選單樹。</param>
        /// <returns>樹狀文字；空樹為空字串。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="tree"/> 為 null。</exception>
        public static string Format(MenuTree tree)
        {
            if (tree == null) throw new ArgumentNullException(nameof(tree));

            return FormatNodes(tree.TopLevelNodes);
        }

        /// <summary>
        /// 把節點與其子孫轉成文字，節點本身在第一行。
        /// </summary>
        /// <param name="node">節點；傳樹根時等同 <see cref="Format(MenuTree)"/>。</param>
        /// <returns>樹狀文字。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> 為 null。</exception>
        public static string Format(MenuNode node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));

            return node.Parent == null ? FormatNodes(node.Children) : FormatNodes(new[] { node });
        }

        private static string FormatNodes(IEnumerable<MenuNode> topNodes)
        {
            var builder = new StringBuilder();
            foreach (var node in topNodes)
            {
                builder.Append(node.Name).Append(Environment.NewLine);
                AppendChildren(builder, node, string.Empty);
            }

            return builder.ToString();
        }

        private static void AppendChildren(StringBuilder builder, MenuNode parent, string indent)
        {
            var children = parent.Children;
            for (var i = 0; i < children.Count; i++)
            {
                var isLast = i == children.Count - 1;
                builder.Append(indent).Append(isLast ? LAST_BRANCH : BRANCH).Append(children[i].Name).Append(Environment.NewLine);
                AppendChildren(builder, children[i], indent + (isLast ? SPACE : VERTICAL));
            }
        }
    }
}