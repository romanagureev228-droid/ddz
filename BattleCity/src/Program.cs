namespace BattleCity;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--self-test"))
            {
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "self-test-results.txt"), "Проверки правил добавляются на шаге 03.\n");
                return 2;
            }
            string? screenshots = null;
            int index = Array.IndexOf(args, "--smoke-test");
            if (index >= 0)
            {
                screenshots = index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) : Path.Combine(AppContext.BaseDirectory, "screenshots");
                Directory.CreateDirectory(screenshots);
            }
            using var app = new GameApp(screenshots);
            app.Run();
            return 0;
        }
        catch (Exception error)
        {
            string log = Path.Combine(AppContext.BaseDirectory, "error.log");
            try { File.WriteAllText(log, error.ToString()); }
            catch { log = Path.Combine(Path.GetTempPath(), "BattleCity-error.log"); File.WriteAllText(log, error.ToString()); }
            Console.Error.WriteLine(error.Message);
            // В WinExe нет консоли, поэтому показываем расположение журнала в обычном окне Windows.
            if (OperatingSystem.IsWindows()) MessageBox(IntPtr.Zero, "Не удалось запустить игру.\n" + error.Message + "\n\nПодробности: " + log, "Battle City", 0x10);
            return 1;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr handle, string text, string caption, uint type);
}
