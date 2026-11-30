using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CascadeControl.Trees
{
    /// <summary>
    /// 節點名稱前的勾選標記（<c>[ ]</c>、<c>[.]</c>、<c>[x]</c>）與 <see cref="MenuCheckSet"/> 勾選狀態之間的轉換。
    /// </summary>
    /// <remarks>
    /// 標記是節點名稱的一部分，所以 CSV 檔案格式不需要變：讀檔後用 <see cref="TryRemoveMarks"/> 拆掉標記還原成勾選，存檔前用 <see cref="AddMarks"/> 加回標記。
    /// 葉節點只有 <c>[ ]</c> 與 <c>[x]</c>；父節點另有 <c>[.]</c>，代表自己勾了但子孫沒有全勾。
    /// 這個類別不相依 System.Windows.Forms。
    /// </remarks>
    public static class MenuCheckMarks
    {
        /// <summary>
        /// 沒勾選的標記。
        /// </summary>
        public const string UNCHECKED_MARK = "[ ]";

        /// <summary>
        /// 自己勾了但子孫沒有全勾的標記。
        /// </summary>
        public const string PARTIAL_MARK = "[.]";

        /// <summary>
        /// 自己與子孫全勾的標記。
        /// </summary>
        public const string CHECKED_MARK = "[x]";

        private static readonly Regex MarkPattern = new Regex(@"^\s*\[\s*([xX.]?)\s*\]\s*(\S.*)$", RegexOptions.Compiled | RegexOptions.Singleline);

        /// <summary>
        /// 解析節點名稱開頭的標記。括號內外的空白都忽略，<c>x</c> 不分大小寫；只拆最前面一個標記。
        /// </summary>
        /// <param name="name">節點名稱。</param>
        /// <param name="text">去掉標記與前後空白後的文字；解析失敗時為 null。</param>
        /// <param name="isChecked"><c>[x]</c> 與 <c>[.]</c> 都是 true；<c>[ ]</c> 是 false。</param>
        /// <returns>名稱以標記開頭且標記後面還有文字時為 true。</returns>
        public static bool TryParseName(string name, out string text, out bool isChecked)
        {
            text = null;
            isChecked = false;
            if (name == null) return false;

            var match = MarkPattern.Match(name);
            if (!match.Success) return false;

            isChecked = match.Groups[1].Length > 0;
            text = match.Groups[2].Value.TrimEnd();
            return true;
        }

        /// <summary>
        /// 拆掉每個節點名稱前的標記，還原成沒有標記的樹與對應的勾選。
        /// </summary>
        /// <param name="marked">名稱帶標記的樹。</param>
        /// <param name="tree">去掉標記的新樹；失敗時為 null。</param>
        /// <param name="checks">對應 <paramref name="tree"/> 的勾選，<see cref="MenuCheckSet.History"/> 是乾淨的；失敗時為 null。</param>
        /// <returns>
        /// 樹不是空的、每個節點名稱都以標記開頭且標記後面有文字，而且拆掉標記後同層兄弟不撞名時為 true；否則為 false。
        /// </returns>
        public static bool TryRemoveMarks(MenuTree marked, out MenuTree tree, out MenuCheckSet checks)
        {
            tree = null;
            checks = null;
            if (marked == null || marked.IsEmpty) return false;

            var result = new MenuTree();
            var checkedNodes = new List<MenuNode>();
            if (!TryCopyChildren(marked.Root, result.Root, checkedNodes)) return false;

            var set = new MenuCheckSet(result);
            foreach (var node in checkedNodes) set.Check(node);

            // 載入時補勾的步驟不該讓使用者按復原退掉。
            set.History = new MenuHistory();

            tree = result;
            checks = set;
            return true;
        }

        /// <summary>
        /// 依勾選狀態在每個節點名稱前加上標記。
        /// </summary>
        /// <param name="checks">要輸出的勾選。</param>
        /// <returns>名稱帶標記的新樹，結構與順序和 <see cref="MenuCheckSet.Tree"/> 相同。</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="checks"/> 為 null。</exception>
        public static MenuTree AddMarks(MenuCheckSet checks)
        {
            if (checks == null) throw new System.ArgumentNullException(nameof(checks));

            var result = new MenuTree();
            AddMarkedChildren(checks, checks.Tree.Root, result.Root);
            return result;
        }

        private static bool TryCopyChildren(MenuNode source, MenuNode target, List<MenuNode> checkedNodes)
        {
            foreach (var child in source.Children)
            {
                if (!TryParseName(child.Name, out var text, out var isChecked)) return false;
                if (target.ContainsChild(text)) return false;

                var copy = target.GetOrAddChild(text);
                if (isChecked) checkedNodes.Add(copy);
                if (!TryCopyChildren(child, copy, checkedNodes)) return false;
            }

            return true;
        }

        private static void AddMarkedChildren(MenuCheckSet checks, MenuNode source, MenuNode target)
        {
            foreach (var child in source.Children)
            {
                var copy = target.GetOrAddChild($"{MarkOf(checks, child)} {child.Name}");
                AddMarkedChildren(checks, child, copy);
            }
        }

        private static string MarkOf(MenuCheckSet checks, MenuNode node)
        {
            if (!checks.IsChecked(node)) return UNCHECKED_MARK;
            return checks.IsFullyChecked(node) ? CHECKED_MARK : PARTIAL_MARK;
        }
    }
}
