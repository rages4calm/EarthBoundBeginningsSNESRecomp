using System.Windows.Forms;
using Companion.Launcher.Windows;

internal static class Program
{
    /// <summary>--game FOLDER opens on another copy of the game; otherwise the folder this launcher sits in. --rom FILE is what
    /// the player chose in RecompLauncher (recomplauncher.json).</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        HostPlatform.Ask = (_, title, question) => Task.FromResult(
            MessageBox.Show(Form.ActiveForm, question, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK);
        string? game = null;
        var rest = new List<string>();
        for (var i = 0; i < args.Length; i++)
            if (args[i] == "--game" && i + 1 < args.Length) game = args[++i];
            else if (args[i] == "--rom" && i + 1 < args.Length) RecompLauncherHome.Rom = args[++i];
            else rest.Add(args[i]);
        return CompanionApplication.Run(new GameAdapter(gameFolder: game), rest.ToArray());
    }
}
