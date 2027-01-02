namespace PenguinTwitchBot.Database.Repository
{
    public interface IViewerNameChangesRepository : IGenericRepository<ViewerNameChange>
    {
        /// <summary>
        /// Adds a history row if the viewer's names differ from the stored ones. Call before saving the viewer;
        /// the caller saves both together.
        /// </summary>
        Task<ViewerNameChange?> RecordIfChangedAsync(Viewer viewer);
    }
}
