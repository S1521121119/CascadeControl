using CascadeControl.State;
using CascadeControl.Trees;
using CascadeControl.Trees.Csv;
using CascadeControl.Trees.Text;
using CascadeControl.Views.Diagram;
using MindMap.Dialogs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MindMap
{
    public partial class MainForm : Form
    {
        private const string NOTE_ROOT_NAME = "Note";
        private const string TASK_ROOT_NAME = "Task";
        private const string ITEM_01_NAME = "Item 01";
        private const string ITEM_02_NAME = "Item 02";
        private const string ITEM_03_NAME = "Item 03";
        private const string ITEM_03_01_NAME = "Item 04";
        private const string ITEM_03_02_NAME = "Item 05";
        private const string FILE_FILTER = "CSV (*.csv)|*.csv|All files (*.*)|*.*";

        // 目前文件：存檔路徑（新文件為 null）與是否有未存的變更。
        private string _filePath;

        private bool _dirty;

        private DocumentMode _mode = DocumentMode.Note;

        public MainForm() : this(null)
        {
        }

        /// <param name="startupPath">要開啟的 CSV；null、空字串或檔案不存在時開一份新文件。</param>
        public MainForm(string startupPath)
        {
            InitializeComponent();
            Icon = Properties.Resources.MindMap;
            diagramView1.State.TreeEdited += State_TreeEdited;
            CheckState.CheckedChanged += CheckState_CheckedChanged;
            diagramView1.DrawSettingsChanged += (sender, e) => UpdateZoomStatus();
            diagramView1.SaveImageDialogOpening += DiagramView1_SaveImageDialogOpening;
            EnableFileDrop(this);

            if (!string.IsNullOrEmpty(startupPath) && File.Exists(startupPath)) OpenFile(startupPath);
            else NewDocument(DocumentMode.Note);

            UpdateZoomStatus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel && !ConfirmDiscardChanges()) e.Cancel = true;
        }

        #region 文件

        private CascadeCheckableState CheckState => (CascadeCheckableState)diagramView1.State;

        private void NewDocument(DocumentMode mode)
        {
            var tree = new MenuTree();
            var root = mode == DocumentMode.Note ? NOTE_ROOT_NAME : TASK_ROOT_NAME;
            var rootNode = tree.AddPath(root);
            rootNode.GetOrAddChild(ITEM_01_NAME);
            rootNode.GetOrAddChild(ITEM_02_NAME);
            var subNode = tree.AddPath(root, ITEM_03_NAME);
            subNode.GetOrAddChild(ITEM_03_01_NAME);
            subNode.GetOrAddChild(ITEM_03_02_NAME);

            LoadTree(tree, null, mode, null);
            if (mode == DocumentMode.Task) diagramView1.UncheckedDisplay = CascadeDiagramUncheckedDisplay.Dimmed;

            diagramView1.SetExpanded(rootNode, true);
            diagramView1.SetExpanded(subNode, true);
            diagramView1.TrySelectNode(rootNode);
        }

        private void OpenFile(string filePath)
        {
            var tree = MenuTreeCsvFile.Load(filePath, out IList<string> warnings);
            if (warnings.Count > 0)
                MessageBox.Show(this, string.Join(Environment.NewLine, warnings), "Open", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            LoadDocument(tree, filePath);
        }

        // 載入 CSV 讀出的樹；filePath 為 null 時是還沒存檔的新文件。
        private void LoadDocument(MenuTree tree, string filePath)
        {
            // 空檔案也至少要有一個根節點。
            if (tree.IsEmpty) tree.AddPath(NOTE_ROOT_NAME);

            // 每個節點都有勾選標記才是 Task Mode；否則是 Note Mode，名稱原樣保留。
            if (MenuCheckMarks.TryRemoveMarks(tree, out var plainTree, out var checks)) LoadTree(plainTree, filePath, DocumentMode.Task, checks);
            else LoadTree(tree, filePath, DocumentMode.Note, null);
        }

        private void LoadTree(MenuTree tree, string filePath, DocumentMode mode, MenuCheckSet checks)
        {
            diagramView1.SetTree(tree);
            if (checks != null) CheckState.CheckSet = checks;
            ApplyMode(mode);
            _filePath = filePath;
            _dirty = false;
            UpdateTitle();
            UpdateTreeStatus();
        }

        private void ApplyMode(DocumentMode mode)
        {
            _mode = mode;
            var isTask = mode == DocumentMode.Task;

            diagramView1.ShowChecks = isTask;

            // MindMapDiagramView.FindMenuItem 只看 Enabled，所以 Note Mode 也要停用，否則 F4 還是會作用。
            mnuViewShowUnchecked.Visible = isTask;
            mnuViewShowUnchecked.Enabled = isTask;
        }

        /// <returns>有存檔時為 true；使用者取消另存對話框或寫檔失敗時為 false。</returns>
        private bool Save(bool saveAs)
        {
            diagramView1.EndEdit(commit: true);

            var filePath = _filePath;
            if (saveAs || filePath == null)
            {
                using (var dialog = new SaveFileDialog { Filter = FILE_FILTER, FileName = DefaultSaveFileName() })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                    filePath = dialog.FileName;
                }
            }

            try
            {
                MenuTreeCsvFile.Save(DocumentTree(), filePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                MessageBox.Show(this, ex.Message, "Save", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            _filePath = filePath;
            _dirty = false;
            UpdateTitle();
            return true;
        }

        // 要寫出的樹；Task Mode 會加上勾選標記。
        private MenuTree DocumentTree() => _mode == DocumentMode.Task ? MenuCheckMarks.AddMarks(CheckState.CheckSet) : diagramView1.Tree;

        /// <summary>
        /// 另存對話框預設的檔名：已存過檔時是目前的檔名，新文件是帶時間的 MindMap_yyyy-MM-dd_HHmmss.csv。
        /// </summary>
        private string DefaultSaveFileName() => Path.GetFileName(_filePath ?? $"MindMap_{DateTime.Now:yyyy-MM-dd_HHmmss}.csv");

        // 圖上「另存圖片」的預設檔名和 File > Save As 相同（副檔名由圖依格式換掉）。
        private void DiagramView1_SaveImageDialogOpening(object sender, CascadeSaveImageEventArgs e) => e.FileName = DefaultSaveFileName();

        /// <summary>
        /// 有未存的變更時詢問是否存檔。
        /// </summary>
        /// <returns>可以丟掉目前文件（已存檔、選擇不存或本來就沒有變更）時為 true；選擇取消或存檔失敗時為 false。</returns>
        private bool ConfirmDiscardChanges()
        {
            if (!_dirty) return true;

            switch (MessageBox.Show(this, $"Save changes to {DocumentName}?", "MindMap", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question))
            {
                case DialogResult.Yes: return Save(saveAs: false);
                case DialogResult.No: return true;
                default: return false;
            }
        }

        private string DocumentName => _filePath == null ? "Untitled" : Path.GetFileName(_filePath);

        private void UpdateTitle()
        {
            Text = $"{DocumentName}{(_dirty ? " *" : string.Empty)} - MindMap";
        }

        private void State_TreeEdited(object sender, CascadeTreeEditedEventArgs e)
        {
            // 全部刪光時補一個根節點；在同一組歷史步驟裡，復原時一起還原。
            if ((e.Action == CascadeEditAction.Delete || e.Action == CascadeEditAction.Cut) && diagramView1.Tree.IsEmpty)
            {
                diagramView1.State.InsertNode(diagramView1.Tree.Root, 0, _mode == DocumentMode.Task ? TASK_ROOT_NAME : NOTE_ROOT_NAME);
                return;
            }

            _dirty = true;
            UpdateTitle();
            UpdateTreeStatus();
        }

        // 勾選改變不會觸發 TreeEdited，所以另外接。
        private void CheckState_CheckedChanged(object sender, MenuCheckChangedEventArgs e)
        {
            if (_mode != DocumentMode.Task) return;

            _dirty = true;
            UpdateTitle();
        }

        #endregion 文件

        #region 拖放開啟

        /// <summary>
        /// 讓 <paramref name="control"/> 與它底下的所有子控制項都能接收拖進來的 CSV。
        /// </summary>
        /// <remarks>拖放事件不會從子控制項往上傳到表單，所以每個子控制項都要接；之後才加入的子控制項（例如編輯框）也接。</remarks>
        private void EnableFileDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += Form_DragEnter;
            control.DragDrop += Form_DragDrop;
            control.ControlAdded += (sender, e) => EnableFileDrop(e.Control);

            foreach (Control child in control.Controls) EnableFileDrop(child);
        }

        private void Form_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = TryGetDroppedCsv(e.Data, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void Form_DragDrop(object sender, DragEventArgs e)
        {
            if (!TryGetDroppedCsv(e.Data, out string filePath)) return;

            // 在拖放事件裡跳出訊息框會讓來源的檔案總管卡住，等拖放結束再詢問與載入。
            BeginInvoke(new Action(() =>
            {
                Activate();
                if (ConfirmDiscardChanges()) OpenFile(filePath);
            }));
        }

        /// <summary>
        /// 拖進來的是不是一個 .csv 檔；拖了多個檔案時取第一個 .csv。
        /// </summary>
        private static bool TryGetDroppedCsv(IDataObject data, out string filePath)
        {
            filePath = (data?.GetData(DataFormats.FileDrop) as string[])?
                .FirstOrDefault(path => string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase) && File.Exists(path));
            return filePath != null;
        }

        #endregion 拖放開啟

        #region 狀態列

        private void DiagramView1_SelectedPathChanged(object sender, CascadeNodeEventArgs e) => UpdateTreeStatus();

        private void DiagramView1_MultiSelectionChanged(object sender, EventArgs e) => UpdateTreeStatus();

        private void UpdateTreeStatus()
        {
            var tree = diagramView1.Tree;
            var nodeCount = tree == null ? 0 : CountDescendants(tree.Root);
            var multiCount = diagramView1.MultiSelectedNodes.Count;
            var selection = multiCount > 0 ? $"{multiCount} nodes"
                : diagramView1.SelectedNode == null ? "(none)"
                : diagramView1.SelectedPathText;

            lblTreeInfo.Text = $"Nodes: {nodeCount}    Levels: {tree?.Height ?? 0}    Selected: {selection}";
        }

        private static int CountDescendants(MenuNode node) => node.Children.Sum(child => 1 + CountDescendants(child));

        private void UpdateZoomStatus()
        {
            lblZoom.Text = $"{diagramView1.ZoomPercent}%";
        }

        #endregion 狀態列

        #region 功能表：File

        private void MnuFileNew_Click(object sender, EventArgs e)
        {
            if (!ConfirmDiscardChanges()) return;

            using (var dialog = new ModeSelectionModal())
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) NewDocument(dialog.SelectedMode);
            }
        }

        private void MnuFileOpen_Click(object sender, EventArgs e)
        {
            if (!ConfirmDiscardChanges()) return;

            using (var dialog = new OpenFileDialog { Filter = FILE_FILTER })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) OpenFile(dialog.FileName);
            }
        }

        private void MnuFileSave_Click(object sender, EventArgs e) => Save(saveAs: false);

        private void MnuFileSaveAs_Click(object sender, EventArgs e) => Save(saveAs: true);

        private void MnuFileExit_Click(object sender, EventArgs e) => Close();

        #endregion 功能表：File

        #region 功能表：Edit

        // Edit 的快捷鍵由圖自己處理（功能表只顯示文字），所以停用項目不會擋到按鍵。
        private void MnuEdit_DropDownOpening(object sender, EventArgs e)
        {
            var hasTarget = diagramView1.SelectedNode != null || diagramView1.MultiSelectedNodes.Count > 0;

            mnuEditUndo.Enabled = diagramView1.CanUndo;
            mnuEditRedo.Enabled = diagramView1.CanRedo;
            mnuEditCut.Enabled = hasTarget;
            mnuEditCopy.Enabled = hasTarget;
            mnuEditDelete.Enabled = hasTarget;
            mnuEditInsert.Enabled = diagramView1.SelectedNode != null;
        }

        private void MnuEditUndo_Click(object sender, EventArgs e) => diagramView1.Undo();

        private void MnuEditRedo_Click(object sender, EventArgs e) => diagramView1.Redo();

        private void MnuEditCut_Click(object sender, EventArgs e) => diagramView1.Cut();

        private void MnuEditCopy_Click(object sender, EventArgs e) => diagramView1.Copy();

        private void MnuEditPaste_Click(object sender, EventArgs e) => diagramView1.Paste(before: false);

        private void MnuEditDelete_Click(object sender, EventArgs e) => diagramView1.Delete();

        private void MnuEditSelectAll_Click(object sender, EventArgs e) => diagramView1.SelectAll();

        private void MnuEditInsert_Click(object sender, EventArgs e) => diagramView1.BeginInsert(before: false);

        #endregion 功能表：Edit

        #region 功能表：View

        private void MnuView_DropDownOpening(object sender, EventArgs e)
        {
            mnuViewShowIndex.Checked = diagramView1.ShowIndex;
            mnuViewShowChildCount.Checked = diagramView1.ShowChildCount;
            mnuViewShowUnchecked.Checked = diagramView1.UncheckedDisplay == CascadeDiagramUncheckedDisplay.Dimmed;
        }

        private void MnuViewZoomIn_Click(object sender, EventArgs e) => diagramView1.ZoomIn();

        private void MnuViewZoomOut_Click(object sender, EventArgs e) => diagramView1.ZoomOut();

        private void MnuViewResetZoom_Click(object sender, EventArgs e) => diagramView1.ResetZoom();

        private void MnuFitToWindow_Click(object sender, EventArgs e) => diagramView1.FitToWindow();

        private void MnuViewShowIndex_Click(object sender, EventArgs e) => diagramView1.ShowIndex = !diagramView1.ShowIndex;

        private void MnuViewShowChildCount_Click(object sender, EventArgs e) => diagramView1.ShowChildCount = !diagramView1.ShowChildCount;

        private void MnuViewShowUnchecked_Click(object sender, EventArgs e)
        {
            diagramView1.UncheckedDisplay = diagramView1.UncheckedDisplay == CascadeDiagramUncheckedDisplay.Dimmed
                ? CascadeDiagramUncheckedDisplay.Hidden
                : CascadeDiagramUncheckedDisplay.Dimmed;
        }

        #endregion 功能表：View

        #region 功能表：Tools

        private void MnuTools_DropDownOpening(object sender, EventArgs e)
        {
            mnuToolsConvertToNote.Enabled = _mode != DocumentMode.Note;
            mnuToolsConvertToTask.Enabled = _mode != DocumentMode.Task;
            mnuToolsExport.Enabled = diagramView1.CanSaveImage;
        }

        private void MnuToolsConvertToNote_Click(object sender, EventArgs e) => ConvertTo(DocumentMode.Note);

        private void MnuToolsConvertToTask_Click(object sender, EventArgs e) => ConvertTo(DocumentMode.Task);

        private void ConvertTo(DocumentMode mode)
        {
            if (mode == _mode) return;

            var answer = MessageBox.Show(this, "Converting clears all check marks and the undo history. Continue?", "MindMap", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            diagramView1.EndEdit(commit: true);

            // 換上全新的勾選：勾選全部清掉，Undo 歷史也一起清。
            CheckState.CheckSet = new MenuCheckSet(diagramView1.Tree);
            ApplyMode(mode);
            if (mode == DocumentMode.Task) diagramView1.UncheckedDisplay = CascadeDiagramUncheckedDisplay.Dimmed;

            _dirty = true;
            UpdateTitle();
        }

        private void MnuToolsImport_Click(object sender, EventArgs e)
        {
            if (!ConfirmDiscardChanges()) return;

            using (var dialog = new ImportCsv())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                // 匯入的內容還沒存檔，關閉前要提醒。
                LoadDocument(dialog.Tree, null);
                _dirty = true;
                UpdateTitle();
            }
        }

        private void MnuToolsExportImage_Click(object sender, EventArgs e)
        {
            diagramView1.EndEdit(commit: true);
            var image = diagramView1.CreateImage();
            if (image == null) return;

            using (var dialog = ExportPreview.ForImage(image, ExportFileName(".png"))) dialog.ShowDialog(this);
        }

        // 整棵樹（不管展開與否）的樹狀文字。
        private void MnuToolsExportTree_Click(object sender, EventArgs e)
        {
            diagramView1.EndEdit(commit: true);

            using (var dialog = ExportPreview.ForText(MenuTreeText.Format(DocumentTree()), ExportFileName(".txt"))) dialog.ShowDialog(this);
        }

        private string ExportFileName(string extension) => Path.ChangeExtension(DefaultSaveFileName(), extension);

        #endregion 功能表：Tools
    }
}