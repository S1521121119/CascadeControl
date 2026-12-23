using CascadeControl.Common;
using CascadeControl.State;
using CascadeControl.Trees;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CascadeControl.Views
{
    /// <summary>
    /// 以 WinForms <see cref="TreeView"/> 呈現 <see cref="State"/> 的選單樹；可以單獨使用，也可以和其他 <see cref="ICascadeView"/> 共享同一份 <see cref="State"/>。
    /// </summary>
    /// <remarks>
    /// 匯入 CSV：以 <see cref="Trees.Csv.MenuTreeCsvFile.Load"/> 讀出 <see cref="MenuTree"/>，再交給 <see cref="SetTree"/>。
    /// <para>
    /// 和 <see cref="TreeView"/> 同名的成員（<see cref="SelectedNode"/>、<see cref="PathSeparator"/>、<see cref="NodeMouseClick"/>）以 <see cref="ICascadeView"/> 的定義為準；
    /// 其他 <see cref="TreeView"/> 功能（圖示、展開收合、外觀等）照常使用。
    /// 節點內容由 <see cref="State"/> 決定，請不要直接增減 <see cref="Nodes"/>；每個 <see cref="TreeNode"/> 的 <see cref="TreeNode.Tag"/> 是對應的 <see cref="ICascadeNode"/>。
    /// 編輯樹時沿用既有的 <see cref="TreeNode"/>，展開狀態與自行設定的圖示、顏色等都會保留。
    /// </para>
    /// <para>
    /// 編輯快捷鍵與其他檢視相同，對象是 <see cref="SelectedNode"/>（沒有多選）。<see cref="TreeView.LabelEdit"/> 設為 true 時，
    /// 點已選取的節點文字也能改名，走的是 <see cref="BeginRename()"/>，所以同樣受 <see cref="ReadOnly"/> 限制、可以復原。
    /// </para>
    /// </remarks>
    [DesignerCategory("")]
    [ToolboxItem(true)]
    public class CascadeTreeView : TreeView, ICascadeView
    {
        private const int WM_SETFOCUS = 0x0007;
        private const int WM_HSCROLL = 0x0114;
        private const int WM_VSCROLL = 0x0115;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_XBUTTONDOWN = 0x020B;
        private const int WM_MOUSEHWHEEL = 0x020E;

        private const int MIN_EDIT_WIDTH = 120;

        // 不是 MenuNode 的來源可能是有環的圖，只先載入這幾層，其餘展開時再載入。
        private const int LAZY_LEVELS = 2;

        private CascadeState _state;
        private bool _readOnly = true;

        // 正在把 State 的內容套到 TreeView；這時 TreeView 的選取事件不回寫 State。
        private bool _syncing;

        // 正在處理 WM_SETFOCUS；原生 TreeView 會在這時自動選取第一個節點。
        private bool _gettingFocus;

        // 雙擊按下時點到的節點，放開時觸發 NodeActivated。
        private TreeNode _doubleClickNode;

        // 正在進行的就地編輯；沒有在編輯時為 null。
        private EditSession _edit;

        /// <summary>
        /// 建立控制項。
        /// </summary>
        public CascadeTreeView()
        {
            // 選取可能由其他檢視改變，沒有焦點時也要看得到。
            base.HideSelection = false;

            _state = new CascadeCheckableState();
            AttachState();
        }

        #region 設定與狀態

        /// <summary>
        /// 目前綁定的共享狀態。不可設為 null。
        /// </summary>
        /// <remarks>預設每個控制項各自持有一份 <see cref="CascadeCheckableState"/>，與其他檢視相同；這個控制項本身不顯示它的勾選狀態。</remarks>
        /// <exception cref="ArgumentNullException">設為 null。</exception>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CascadeState State
        {
            get => _state;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                if (ReferenceEquals(_state, value)) return;

                DetachState();
                _state = value;
                AttachState();
            }
        }

        /// <summary>
        /// 目前顯示的選單樹；尚未設定或已清空時為 null。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MenuTree Tree => _state.Tree;

        /// <summary>
        /// 目前選取的最深節點；未選取時為 null。要改變選取請用 <see cref="TrySelectNode"/>。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public new ICascadeNode SelectedNode => _state.SelectedNode;

        /// <summary>
        /// 由淺至深的選取路徑；未選取時為空集合。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IReadOnlyList<ICascadeNode> SelectedPath => _state.SelectedPath;

        /// <summary>
        /// 目前選取路徑上各層節點名稱以 <see cref="PathSeparator"/> 串接的字串；未選取時為空字串。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SelectedPathText => _state.SelectedPathText;

        /// <summary>
        /// 目前的選取是否停在葉節點。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsLeafSelected => _state.IsLeafSelected;

        /// <summary>
        /// <see cref="SelectedPathText"/> 使用的層級分隔字串，存在 <see cref="State"/>。
        /// </summary>
        [Category("Cascade")]
        [Description("SelectedPathText 與事件參數 PathText 使用的層級分隔字串。")]
        [DefaultValue(CascadeNavigator.DEFAULT_PATH_SEPARATOR)]
        public new string PathSeparator
        {
            get => _state.PathSeparator;
            set => _state.PathSeparator = value;
        }

        /// <summary>
        /// 由 <see cref="State"/> 產生的節點。請把它當成唯讀的集合，要改樹請用編輯指令或 <see cref="SetTree"/>。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public new TreeNodeCollection Nodes => base.Nodes;

        /// <summary>
        /// 沒有焦點時是否隱藏選取的節點；和 <see cref="TreeView"/> 不同，預設為 false，才看得到其他檢視改變的選取。
        /// </summary>
        [DefaultValue(false)]
        public new bool HideSelection
        {
            get => base.HideSelection;
            set => base.HideSelection = value;
        }

        /// <summary>
        /// 是否唯讀，預設為 true。唯讀時只能複製，改到樹的步驟也不能復原或重做。
        /// </summary>
        [Category("Cascade")]
        [Description("true：只能複製；false：可以用快捷鍵與編輯指令改樹。只對 SetTree 顯示的樹有作用。")]
        [DefaultValue(true)]
        public bool ReadOnly
        {
            get => _readOnly;
            set
            {
                _readOnly = value;
                if (value) AbortEdit();
            }
        }

        /// <summary>
        /// 是否正在就地編輯節點名稱。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsEditing => _edit != null;

        /// <summary>
        /// 現在能不能復原；那一步改到樹時，控制項不可以是唯讀。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CanUndo => _state.History.CanUndo && (CanEdit || !_state.History.UndoChangesTree);

        /// <summary>
        /// 現在能不能重做；那一步改到樹時，控制項不可以是唯讀。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CanRedo => _state.History.CanRedo && (CanEdit || !_state.History.RedoChangesTree);

        /// <inheritdoc />
        public void SetTree(MenuTree tree) => _state.SetTree(tree);

        /// <inheritdoc />
        public void Clear() => _state.Clear();

        /// <inheritdoc />
        public bool TrySelectNode(MenuNode node) => _state.TrySelectNode(node);

        /// <inheritdoc />
        public bool TrySelectPath(IEnumerable<ICascadeNode> path) => _state.TrySelectPath(path);

        /// <inheritdoc />
        public bool StepBack() => _state.StepBack();

        /// <inheritdoc />
        public bool StepForward() => _state.StepForward();

        #endregion 設定與狀態

        #region 事件

        /// <summary>
        /// 選取路徑改變後觸發，包含 <see cref="SetTree"/>、<see cref="Clear"/> 與導覽操作。
        /// </summary>
        [Category("Cascade")]
        public event EventHandler<CascadeNodeEventArgs> SelectedPathChanged;

        /// <summary>
        /// 左鍵雙擊節點，或在選取的節點上按 Enter 之後觸發。
        /// </summary>
        [Category("Cascade")]
        public event EventHandler<CascadeNodeEventArgs> NodeActivated;

        /// <summary>
        /// 用滑鼠點了節點（文字或圖示）之後觸發，左鍵、右鍵都會，這時該節點已經選取；點展開鈕或空白處不觸發。
        /// </summary>
        [Category("Cascade")]
        public new event EventHandler<CascadeNodeMouseEventArgs> NodeMouseClick;

        /// <summary>
        /// 觸發 <see cref="SelectedPathChanged"/>。
        /// </summary>
        protected virtual void OnSelectedPathChanged(CascadeNodeEventArgs e) => SelectedPathChanged?.Invoke(this, e);

        /// <summary>
        /// 觸發 <see cref="NodeActivated"/>。
        /// </summary>
        protected virtual void OnNodeActivated(CascadeNodeEventArgs e) => NodeActivated?.Invoke(this, e);

        /// <summary>
        /// 觸發 <see cref="NodeMouseClick"/>。
        /// </summary>
        protected virtual void OnNodeMouseClick(CascadeNodeMouseEventArgs e) => NodeMouseClick?.Invoke(this, e);

        #endregion 事件

        #region State 與 TreeView 同步

        private void AttachState()
        {
            _state.Invalidated += State_Invalidated;
            _state.SelectedPathChanged += State_SelectedPathChanged;
            State_Invalidated(CascadeStateInvalidation.Reset);
        }

        private void DetachState()
        {
            AbortEdit();
            _state.Invalidated -= State_Invalidated;
            _state.SelectedPathChanged -= State_SelectedPathChanged;
        }

        // 先於 SelectedPathChanged 觸發，所以訂閱端收到事件時畫面已經同步。
        private void State_Invalidated(CascadeStateInvalidation kind)
        {
            if (kind == CascadeStateInvalidation.TrailCleared) return;

            if (kind != CascadeStateInvalidation.SelectionChanged)
            {
                // 編輯框的對象可能已經不在或改了名，直接關掉、不套用。
                AbortEdit();
                SyncAllNodes(reuse: kind == CascadeStateInvalidation.Refreshed && Tree != null);
            }

            SyncSelection();
        }

        private void State_SelectedPathChanged(object sender, CascadeNodeEventArgs e) => OnSelectedPathChanged(e);

        // 同步期間 TreeView 自己改變的選取（例如移除選取的節點）不回寫 State。
        private void RunSync(Action action)
        {
            var previous = _syncing;
            _syncing = true;
            try
            {
                action();
            }
            finally
            {
                _syncing = previous;
            }
        }

        private void SyncAllNodes(bool reuse) => RunSync(() =>
        {
            BeginUpdate();
            try
            {
                var existing = new Dictionary<ICascadeNode, TreeNode>();
                if (reuse) CollectNodes(base.Nodes, existing);
                else base.Nodes.Clear();

                SyncNodes(base.Nodes, _state.TopLevelNodes, existing, LAZY_LEVELS);
            }
            finally
            {
                EndUpdate();
            }
        });

        private static void CollectNodes(TreeNodeCollection nodes, Dictionary<ICascadeNode, TreeNode> existing)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Tag is ICascadeNode source) existing[source] = node;
                CollectNodes(node.Nodes, existing);
            }
        }

        // 讓 nodes 和 sources 一致。existing 是還沒用到的既有 TreeNode：移動過的節點沿用同一個物件，展開狀態與使用者設定的外觀才會留著。
        private static void SyncNodes(TreeNodeCollection nodes, IReadOnlyList<ICascadeNode> sources, Dictionary<ICascadeNode, TreeNode> existing, int levels)
        {
            var wanted = new HashSet<ICascadeNode>(sources);
            for (var i = nodes.Count - 1; i >= 0; i--)
            {
                if (!(nodes[i].Tag is ICascadeNode source) || !wanted.Contains(source)) nodes.RemoveAt(i);
            }

            for (var i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                var inPlace = i < nodes.Count && ReferenceEquals(nodes[i].Tag, source);

                TreeNode node;
                if (inPlace)
                {
                    node = nodes[i];
                    if (existing.TryGetValue(source, out var mapped) && ReferenceEquals(mapped, node)) existing.Remove(source);
                }
                else if (existing.TryGetValue(source, out node))
                {
                    existing.Remove(source);
                    node.Remove();
                }
                else
                {
                    node = new TreeNode { Tag = source };
                }

                if (!string.Equals(node.Text, source.Name, StringComparison.Ordinal)) node.Text = source.Name;
                if (source is MenuNode || levels > 1) SyncNodes(node.Nodes, CascadeNavigator.ChildrenOf(source), existing, levels - 1);

                // 子節點先接好再放進樹裡，整個子樹一次建立。
                if (!inPlace) nodes.Insert(i, node);
            }

            while (nodes.Count > sources.Count) nodes.RemoveAt(nodes.Count - 1);
        }

        // 逐層載入的來源：補上子節點與孫節點，孫節點決定子節點有沒有展開鈕。MenuNode 一開始就全部載入。
        private void LoadChildren(TreeNode node)
        {
            if (!(node.Tag is ICascadeNode source) || source is MenuNode) return;

            RunSync(() => SyncNodes(node.Nodes, CascadeNavigator.ChildrenOf(source), new Dictionary<ICascadeNode, TreeNode>(), LAZY_LEVELS));
        }

        private void SyncSelection() => RunSync(() =>
        {
            var target = FindTreeNode(_state.SelectedPath);
            if (!ReferenceEquals(base.SelectedNode, target)) base.SelectedNode = target;
        });

        // 依路徑找：同一個 ICascadeNode 可能出現在樹上好幾個位置。找不到時為 null。
        private TreeNode FindTreeNode(IEnumerable<ICascadeNode> path)
        {
            TreeNode current = null;
            foreach (var step in path)
            {
                if (current != null) LoadChildren(current);

                var nodes = current == null ? base.Nodes : current.Nodes;
                current = nodes.Cast<TreeNode>().FirstOrDefault(node => Equals(node.Tag, step));
                if (current == null) return null;
            }

            return current;
        }

        private static List<ICascadeNode> PathOf(TreeNode node)
        {
            var path = new List<ICascadeNode>();
            for (var current = node; current != null; current = current.Parent)
            {
                if (current.Tag is ICascadeNode source) path.Insert(0, source);
            }

            return path;
        }

        /// <inheritdoc />
        protected override void OnBeforeSelect(TreeViewCancelEventArgs e)
        {
            // 取得焦點不算選取：State 沒有選取時維持沒有選取。
            if (!_syncing && _gettingFocus && _state.SelectedNode == null)
            {
                e.Cancel = true;
                return;
            }

            base.OnBeforeSelect(e);

            // 選取以 State 為準，已經改變的選取不能在這裡取消。
            if (_syncing) e.Cancel = false;
        }

        /// <inheritdoc />
        protected override void OnAfterSelect(TreeViewEventArgs e)
        {
            // 建立控制代碼時會重送目前的選取，路徑相同就不用回寫。
            if (!_syncing)
            {
                var path = PathOf(e.Node);
                if (!path.SequenceEqual(_state.SelectedPath)) _state.TrySelectPath(path);
            }

            base.OnAfterSelect(e);
        }

        /// <inheritdoc />
        protected override void OnAfterCollapse(TreeViewEventArgs e)
        {
            // 收合選取節點的祖先時，TreeView 會改選那個祖先；由程式呼叫 Collapse 時不會觸發 AfterSelect，所以在這裡寫回 State。
            if (!_syncing)
            {
                var path = PathOf(e.Node);
                var selected = _state.SelectedPath;
                if (path.Count < selected.Count && path.SequenceEqual(selected.Take(path.Count))) _state.TrySelectPath(path);
            }

            base.OnAfterCollapse(e);
        }

        /// <inheritdoc />
        protected override void OnBeforeExpand(TreeViewCancelEventArgs e)
        {
            LoadChildren(e.Node);
            base.OnBeforeExpand(e);
        }

        #endregion State 與 TreeView 同步

        #region 滑鼠與鍵盤

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_SETFOCUS:
                    _gettingFocus = true;
                    try
                    {
                        base.WndProc(ref m);
                    }
                    finally
                    {
                        _gettingFocus = false;
                    }

                    return;

                // 編輯中按滑鼠：那一下只用來結束編輯。
                case WM_LBUTTONDOWN:
                case WM_RBUTTONDOWN:
                case WM_MBUTTONDOWN:
                case WM_XBUTTONDOWN:
                    if (_edit != null)
                    {
                        CommitPendingEdit();
                        return;
                    }

                    break;

                // 編輯框不會跟著捲動，捲動前先結束編輯。
                case WM_HSCROLL:
                case WM_VSCROLL:
                case WM_MOUSEWHEEL:
                case WM_MOUSEHWHEEL:
                    CommitPendingEdit();
                    break;
            }

            base.WndProc(ref m);
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // 在按下時記住節點：原生的雙擊會展開收合，放開時游標下可能已經是別的節點。
            _doubleClickNode = e.Button == MouseButtons.Left && e.Clicks == 2 ? GetNodeOnItem(e.Location) : null;
            base.OnMouseDown(e);
        }

        /// <inheritdoc />
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            var node = _doubleClickNode;
            _doubleClickNode = null;
            if (node != null && e.Button == MouseButtons.Left) OnNodeActivated(new CascadeNodeEventArgs(PathOf(node), null, PathSeparator));
        }

        /// <inheritdoc />
        protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
        {
            var node = GetNodeOnItem(e.Location);
            if (node != null)
            {
                // 原生的右鍵不改選取；先選取，快顯功能表才能直接對 SelectedNode 下指令。
                if (e.Button == MouseButtons.Right) base.SelectedNode = node;

                OnNodeMouseClick(new CascadeNodeMouseEventArgs(PathOf(node), PathSeparator, e.Button, e.Location, node.Bounds, PointToScreen(e.Location)));
            }

            base.OnNodeMouseClick(e);
        }

        // 點在節點的文字或圖示上時為該節點；展開鈕、勾選框、縮排與空白處為 null。
        private TreeNode GetNodeOnItem(Point location)
        {
            var hit = HitTest(location);
            var onItem = hit.Location == TreeViewHitTestLocations.Label || hit.Location == TreeViewHitTestLocations.Image;
            return onItem && hit.Node?.Tag is ICascadeNode ? hit.Node : null;
        }

        /// <summary>
        /// 處理編輯快捷鍵、Enter（啟動）與 Esc（取消選取）；沒有作用的按鍵照常交給表單。
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_edit != null && _edit.Box.ContainsFocus)
            {
                switch (keyData)
                {
                    case Keys.Enter:
                        EndEdit(commit: true, interactive: true);
                        return true;

                    case Keys.Escape:
                        EndEdit(commit: false);
                        return true;
                }

                return base.ProcessCmdKey(ref msg, keyData);
            }

            switch (keyData)
            {
                case Keys.Enter when SelectedNode != null:
                    OnNodeActivated(_state.CreateNodeEventArgs());
                    return true;

                // 沒有選取時從第一個節點開始。
                case Keys.Up:
                case Keys.Down:
                case Keys.Left:
                case Keys.Right:
                    if (SelectedNode == null && _state.TopLevelNodes.Count > 0) return _state.TrySelectPath(_state.TopLevelNodes.Take(1));
                    break;
            }

            if (CascadeEditShortcuts.TryGetCommand(keyData, out var command)
                && (CanEdit || !CascadeEditShortcuts.ChangesTree(command))
                && TryExecute(command))
            {
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // 回傳 false 表示這個指令不處理（多選、勾選與群組），按鍵交給表單。
        private bool TryExecute(CascadeEditCommand command)
        {
            switch (command)
            {
                case CascadeEditCommand.ClearSelection: return _state.DeselectWithHistory();
                case CascadeEditCommand.Copy: Copy(); return true;
                case CascadeEditCommand.CopyPath: CopyPath(); return true;
                case CascadeEditCommand.Undo: Undo(); return true;
                case CascadeEditCommand.Redo: Redo(); return true;
                case CascadeEditCommand.Cut: Cut(); return true;
                case CascadeEditCommand.Paste: Paste(before: false); return true;
                case CascadeEditCommand.PasteBefore: Paste(before: true); return true;
                case CascadeEditCommand.PasteAsChild: PasteAsChild(); return true;
                case CascadeEditCommand.Delete: Delete(); return true;
                case CascadeEditCommand.Rename: BeginRename(); return true;
                case CascadeEditCommand.Insert: BeginInsert(before: false); return true;
                case CascadeEditCommand.InsertBefore: BeginInsert(before: true); return true;
                case CascadeEditCommand.CreateChild: BeginCreateChild(); return true;
                default: return false;
            }
        }

        #endregion 滑鼠與鍵盤

        #region 編輯指令

        private MenuNode SelectedMenuNode => _state.SelectedNode as MenuNode;

        private bool CanEdit => !_readOnly && Tree != null;

        private bool CanEditNode(MenuNode node) => CanEdit && _state.IsInTree(node);

        private static MenuNode[] Targets(MenuNode node) => node == null ? new MenuNode[0] : new[] { node };

        /// <inheritdoc />
        public bool Copy()
        {
            CommitPendingEdit();
            return CascadeClipboard.CopyNodes(Targets(SelectedMenuNode));
        }

        /// <inheritdoc />
        public bool CopyPath()
        {
            CommitPendingEdit();
            return CascadeClipboard.CopyNodePaths(Targets(SelectedMenuNode));
        }

        /// <inheritdoc />
        public bool Cut()
        {
            CommitPendingEdit();
            var node = SelectedMenuNode;
            return CanEditNode(node) && CascadeClipboard.CopyNodes(Targets(node)) && _state.CutNodes(Targets(node));
        }

        /// <inheritdoc />
        public bool Paste(bool before)
        {
            CommitPendingEdit();
            if (!CanEdit) return false;

            var node = SelectedMenuNode;
            return node == null
                ? PasteInto(Tree.Root, Tree.Root.Children.Count)
                : PasteInto(node.Parent, PositionBeside(node, before));
        }

        /// <inheritdoc />
        public bool PasteAsChild()
        {
            CommitPendingEdit();
            var node = SelectedMenuNode;
            return CanEditNode(node) && node.IsLeaf && PasteInto(node, 0);
        }

        /// <inheritdoc />
        public bool Delete()
        {
            CommitPendingEdit();
            var node = SelectedMenuNode;
            if (!CanEditNode(node) || !CascadeEditPrompts.ConfirmDelete(this, Targets(node))) return false;

            // 對話框開著的時候樹可能被換掉，再確認一次。
            return CanEditNode(node) && _state.DeleteNodes(Targets(node));
        }

        /// <inheritdoc />
        public bool Undo()
        {
            CommitPendingEdit();
            return CanUndo && _state.Undo() != null;
        }

        /// <inheritdoc />
        public bool Redo()
        {
            CommitPendingEdit();
            return CanRedo && _state.Redo() != null;
        }

        private static int PositionBeside(MenuNode node, bool before) => node.SiblingNumber - (before ? 1 : 0);

        private bool PasteInto(MenuNode parent, int position)
        {
            if (!_state.IsInTreeOrRoot(parent)) return false;

            // 其他檢視剪下後還沒貼上的節點，由這裡完成搬移。
            if (CascadeClipboard.TryCompletePendingCutPaste(_state, parent, position, out var pasted)) return pasted;

            return _state.PasteNodes(parent, position, CascadeClipboard.ReadNodes()).Count > 0;
        }

        #endregion 編輯指令

        #region 就地編輯

        /// <inheritdoc />
        public bool BeginInsert(bool before)
        {
            CommitPendingEdit();
            var node = SelectedMenuNode;
            return CanEditNode(node) && OpenPlaceholderEditor(CascadeEditAction.Insert, node.Parent, PositionBeside(node, before));
        }

        /// <inheritdoc />
        public bool BeginCreateChild()
        {
            CommitPendingEdit();
            var node = SelectedMenuNode;
            return CanEditNode(node) && node.IsLeaf && OpenPlaceholderEditor(CascadeEditAction.CreateChild, node, 0);
        }

        /// <inheritdoc />
        public bool BeginRename()
        {
            CommitPendingEdit();
            var node = SelectedMenuNode;
            if (!CanEditNode(node)) return false;

            var treeNode = FindTreeNode(node.FullPath);
            return treeNode != null && OpenEditBox(new EditSession(CascadeEditAction.Rename, node, 0, treeNode, null, CreateEditBox(node.Name)));
        }

        /// <inheritdoc />
        public void EndEdit(bool commit) => EndEdit(commit, interactive: false);

        /// <summary>
        /// 原生的文字編輯改走 <see cref="BeginRename()"/>：改名才會進 <see cref="State"/> 與復原歷史。
        /// </summary>
        protected override void OnBeforeLabelEdit(NodeLabelEditEventArgs e)
        {
            base.OnBeforeLabelEdit(e);

            var canceled = e.CancelEdit;
            e.CancelEdit = true;
            if (canceled || !(e.Node.Tag is MenuNode node) || !CanEditNode(node)) return;

            // 等原生的通知處理完再開編輯框。
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed && CanEditNode(node) && _state.TrySelectNode(node)) BeginRename();
            }));
        }

        // 按 Enter 之前 State 不變，先放一個空白的 TreeNode 讓編輯框有位置可以蓋。
        private bool OpenPlaceholderEditor(CascadeEditAction action, MenuNode parent, int position)
        {
            var parentTreeNode = FindTreeNode(parent.FullPath);
            if (parentTreeNode == null && !ReferenceEquals(parent, Tree.Root)) return false;

            var placeholder = new TreeNode();
            RunSync(() => (parentTreeNode?.Nodes ?? base.Nodes).Insert(position, placeholder));
            return OpenEditBox(new EditSession(action, parent, position, placeholder, placeholder, CreateEditBox(string.Empty)));
        }

        private static TextBox CreateEditBox(string text) => new TextBox
        {
            Name = "txtEdit",
            Text = text,
            ImeMode = ImeMode.NoControl,
            AutoSize = false,
        };

        private bool OpenEditBox(EditSession session)
        {
            _edit = session;

            // 要有控制代碼才算得出節點的位置。
            if (!IsHandleCreated) CreateHandle();
            session.TreeNode.EnsureVisible();

            var bounds = session.TreeNode.Bounds;
            var width = Math.Max(MIN_EDIT_WIDTH, bounds.Width + bounds.Height);
            session.Box.SetBounds(bounds.Left, bounds.Top, width, Math.Max(bounds.Height, session.Box.PreferredHeight));

            Controls.Add(session.Box);
            session.Box.LostFocus += EditBox_LostFocus;
            session.Box.Focus();
            session.Box.SelectAll();
            return true;
        }

        // 焦點離開編輯框就套用；等這一輪訊息處理完再做，不在焦點切換的當下改樹。
        private void EditBox_LostFocus(object sender, EventArgs e)
        {
            var session = _edit;
            if (session == null || session.Prompting || !IsHandleCreated) return;

            BeginInvoke(new Action(() =>
            {
                if (_edit == session && !session.Prompting && !session.Box.ContainsFocus) EndEdit(commit: true);
            }));
        }

        private void CommitPendingEdit()
        {
            if (_edit != null && !_edit.Prompting) EndEdit(commit: true);
        }

        // interactive：使用者按 Enter；名稱含有保留字元時提示並繼續編輯，其他情況直接當成取消。
        private void EndEdit(bool commit, bool interactive)
        {
            var session = _edit;
            if (session == null) return;

            var name = session.Box.Text.Trim();
            if (commit && CascadeEditPrompts.HasReservedCharacter(name))
            {
                if (interactive)
                {
                    session.Prompting = true;
                    try
                    {
                        CascadeEditPrompts.WarnReservedCharacter(this, session.Action);
                    }
                    finally
                    {
                        session.Prompting = false;
                    }

                    if (_edit == session)
                    {
                        session.Box.Focus();
                        session.Box.SelectAll();
                    }

                    return;
                }

                commit = false;
            }

            // 先關編輯框再改樹：State 改完會重新整理，那時已經沒有編輯要中止。
            AbortEdit();
            if (!commit || name.Length == 0) return;

            switch (session.Action)
            {
                case CascadeEditAction.Insert: _state.InsertNode(session.Node, session.Position, name); break;
                case CascadeEditAction.CreateChild: _state.CreateChild(session.Node, name); break;
                case CascadeEditAction.Rename: _state.RenameNode(session.Node, name); break;
            }
        }

        // 不套用，直接關掉編輯框並拿掉空白的 TreeNode。編輯框原本有焦點時把焦點交回控制項。
        private void AbortEdit()
        {
            var session = _edit;
            if (session == null) return;

            _edit = null;
            session.Box.LostFocus -= EditBox_LostFocus;
            if (session.Box.ContainsFocus && CanFocus) Focus();

            Controls.Remove(session.Box);
            session.Box.Dispose();
            if (session.Placeholder != null) RunSync(session.Placeholder.Remove);
        }

        /// <summary>
        /// 就地編輯的狀態。
        /// </summary>
        private sealed class EditSession
        {
            public EditSession(CascadeEditAction action, MenuNode node, int position, TreeNode treeNode, TreeNode placeholder, TextBox box)
            {
                Action = action;
                Node = node;
                Position = position;
                TreeNode = treeNode;
                Placeholder = placeholder;
                Box = box;
            }

            public CascadeEditAction Action { get; }

            /// <summary>改名的節點；插入、建立子節點時是新節點的父節點。</summary>
            public MenuNode Node { get; }

            /// <summary>新節點的位置（0-based）；改名時不使用。</summary>
            public int Position { get; }

            /// <summary>編輯框蓋住的 TreeNode。</summary>
            public TreeNode TreeNode { get; }

            /// <summary>插入、建立子節點時暫時放進樹裡的空白 TreeNode；改名時為 null。</summary>
            public TreeNode Placeholder { get; }

            public TextBox Box { get; }

            /// <summary>正在跳出提示；這時編輯框失去焦點不算結束編輯。</summary>
            public bool Prompting { get; set; }
        }

        #endregion 就地編輯

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing) DetachState();
            base.Dispose(disposing);
        }
    }
}
