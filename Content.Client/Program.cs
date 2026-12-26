using Robust.Client;

namespace Content.Client
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
#if DEVELOPMENT
            // TODO(_WH40K): Remove this block after updating RobustToolbox and checking local startup.
            // 299.3.2 loads duplicate shared types under ContentStart. Only trust local build output.
            if (typeof(ContentStart).Assembly.GetName().Version == new Version(299, 3, 2, 0) &&
                !Array.Exists(args, arg => arg is "--launcher" or "--mount-dir" or "--mount-zip"))
            {
                ContentStart.StartLibrary(args, new GameControllerOptions { Sandboxing = false });
                return;
            }
#endif
            ContentStart.Start(args);
        }
    }
}
