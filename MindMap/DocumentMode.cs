namespace MindMap
{
    /// <summary>
    /// 文件的模式：Note 沒有勾選；Task 每個節點都有勾選（存成 <c>[ ] ITEM</c> 這類 CSV）。
    /// </summary>
    internal enum DocumentMode
    {
        Note,
        Task,
    }
}
