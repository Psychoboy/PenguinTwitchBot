namespace PenguinTwitchBot.Services
{
    public interface IFishImageFiles
    {
        string FishesDirectory { get; }

        Task<string> SaveAsync(Stream image, string baseFileName);

        void DeleteImageAndVariants(string baseFileName);
    }

    public sealed class FishImageFiles(
        ImageProcessingService imageProcessor,
        IWebHostEnvironment webHostEnvironment,
        ILogger<FishImageFiles> logger) : IFishImageFiles
    {
        public string FishesDirectory => Path.Combine(webHostEnvironment.WebRootPath, "fishes");

        public async Task<string> SaveAsync(Stream image, string baseFileName)
        {
            var fishesPath = FishesDirectory;
            Directory.CreateDirectory(fishesPath);
            // Staged first, so a bad image never replaces a good one.
            var stagingPath = Path.Combine(fishesPath, $".staging-{Guid.NewGuid():N}");
            try
            {
                var processed = await imageProcessor.ProcessImageAsync(image, stagingPath, baseFileName);
                foreach (var stagedName in processed.ProcessedFiles.Values.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    File.Move(Path.Combine(stagingPath, stagedName), Path.Combine(fishesPath, stagedName), overwrite: true);
                }
                imageProcessor.DeleteOtherFormats(fishesPath, baseFileName);

                return processed.ProcessedFiles.TryGetValue("original", out var original)
                    ? original
                    : processed.ProcessedFiles.TryGetValue("medium", out var medium)
                        ? medium
                        : $"{baseFileName}.webp";
            }
            finally
            {
                TryDeleteDirectory(stagingPath);
            }
        }

        public void DeleteImageAndVariants(string baseFileName) =>
            imageProcessor.DeleteImageAndVariants(FishesDirectory, baseFileName);

        private void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not remove staging directory {Path}.", path);
            }
        }
    }
}
