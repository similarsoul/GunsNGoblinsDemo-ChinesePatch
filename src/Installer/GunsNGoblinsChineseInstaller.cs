using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("\u67AA\u70AE\u54E5\u5E03\u6797 Demo \u4E00\u952E\u6C49\u5316")]
[assembly: AssemblyDescription("Guns 'n Goblins Demo Chinese patch installer")]
[assembly: AssemblyCompany("Community Chinese Patch")]
[assembly: AssemblyProduct("\u67AA\u70AE\u54E5\u5E03\u6797 Demo \u4E00\u952E\u6C49\u5316")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class Program
{
    private const string GameExe = "Guns 'n Goblins.exe";
    private const string GameFolder = "Guns 'n Goblins Demo";
    private const string Title = "\u67AA\u70AE\u54E5\u5E03\u6797 Demo \u4E00\u952E\u6C49\u5316 v1.0";

    private sealed class Package
    {
        public string ResourceName;
        public string Sha256;

        public Package(string resourceName, string sha256)
        {
            ResourceName = resourceName;
            Sha256 = sha256;
        }
    }

    private static readonly Package[] Packages =
    {
        new Package("GNG.BepInEx.zip", "82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4"),
        new Package("GNG.XUnity.zip", "FBB7D1BBE2C7CC168DA6DCCBC500FB74786A85A548F52495C8A1592AC46407F5"),
        new Package("GNG.Overlay.zip", "251934452A08DEAD0EDB0CE6365C2BD459B7319CD728553AB035B0FC1DC94B84")
    };

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        bool silent = args.Any(a => string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase));
        string gameRoot = ReadArgument(args, "--install-dir") ?? FindGameDirectory();

        if (!IsGameDirectory(gameRoot) && !silent)
        {
            using (FolderBrowserDialog picker = new FolderBrowserDialog())
            {
                picker.Description = "\u8BF7\u9009\u62E9 Guns 'n Goblins Demo \u7684\u5B89\u88C5\u76EE\u5F55";
                picker.ShowNewFolderButton = false;
                if (picker.ShowDialog() == DialogResult.OK)
                    gameRoot = picker.SelectedPath;
            }
        }

        if (!IsGameDirectory(gameRoot))
            return Fail(silent, "\u672A\u627E\u5230 Guns 'n Goblins Demo\u3002\n\u8BF7\u5148\u901A\u8FC7 Steam \u5B89\u88C5\u8BD5\u73A9\u7248\u3002", 2);

        if (!silent)
        {
            DialogResult answer = MessageBox.Show(
                "\u68C0\u6D4B\u5230\u6E38\u620F\u76EE\u5F55\uFF1A\n" + gameRoot +
                "\n\n\u5C06\u5B89\u88C5\uFF1A\n- BepInEx 5.4.23.5\n- XUnity AutoTranslator 5.6.1\n- \u7B80\u4F53\u4E2D\u6587\u7FFB\u8BD1\n- \u5B8C\u6574\u4E2D\u6587\u5B57\u5E93\u4FEE\u590D v1.6\n\n\u539F\u6709\u540C\u540D\u6587\u4EF6\u4F1A\u5148\u5907\u4EFD\u3002\u662F\u5426\u5F00\u59CB\uFF1F",
                Title,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return 1;
        }

        if (!CloseRunningGame(silent))
            return Fail(silent, "\u6E38\u620F\u4ECD\u5728\u8FD0\u884C\u3002\u8BF7\u5173\u95ED\u6E38\u620F\u540E\u518D\u5B89\u88C5\u3002", 3);

        string backupRoot = Path.Combine(
            gameRoot,
            "GNG_Chinese_Backup",
            DateTime.Now.ToString("yyyyMMdd_HHmmss"));

        try
        {
            Directory.CreateDirectory(backupRoot);
            HashSet<string> backedUp = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> createdFiles = new List<string>();

            foreach (Package package in Packages)
            {
                byte[] archiveBytes = ReadAndVerifyPackage(package);
                InstallArchive(archiveBytes, gameRoot, backupRoot, backedUp, createdFiles);
            }

            File.WriteAllLines(
                Path.Combine(backupRoot, "new-files.txt"),
                createdFiles.OrderBy(p => p),
                new UTF8Encoding(true));

            string marker = Path.Combine(gameRoot, "BepInEx", "GNG_Chinese_Patch.txt");
            File.WriteAllText(
                marker,
                "\u67AA\u70AE\u54E5\u5E03\u6797 Demo \u4E2D\u6587\u8865\u4E01 v1.0\r\n" +
                "\u5B89\u88C5\u65F6\u95F4\uFF1A" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" +
                "\u5907\u4EFD\u76EE\u5F55\uFF1A" + backupRoot + "\r\n",
                new UTF8Encoding(true));

            File.WriteAllText(
                Path.Combine(gameRoot, "GNG_Chinese_Install.log"),
                "SUCCESS\r\nGame=" + gameRoot + "\r\nBackup=" + backupRoot + "\r\n",
                new UTF8Encoding(true));

            if (!silent)
            {
                MessageBox.Show(
                    "\u6C49\u5316\u5B89\u88C5\u5B8C\u6210\u3002\n\n\u8BF7\u4ECE Steam \u6B63\u5E38\u542F\u52A8\u6E38\u620F\u3002\u9996\u6B21\u8FDB\u5165\u65B0\u754C\u9762\u65F6\uFF0C\u90E8\u5206\u6587\u672C\u53EF\u80FD\u9700\u8981\u77ED\u6682\u7B49\u5F85\u7FFB\u8BD1\u3002\n\n\u5907\u4EFD\u4F4D\u7F6E\uFF1A\n" + backupRoot,
                    Title,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            return 0;
        }
        catch (Exception ex)
        {
            TryWriteFailureLog(gameRoot, ex);
            return Fail(silent, "\u5B89\u88C5\u5931\u8D25\uFF1A\n" + ex.Message, 10);
        }
    }

    private static string ReadArgument(string[] args, string name)
    {
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(args[i + 1]);
        return null;
    }

    private static int Fail(bool silent, string message, int code)
    {
        if (!silent)
            MessageBox.Show(message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        return code;
    }

    private static bool IsGameDirectory(string path)
    {
        return !string.IsNullOrWhiteSpace(path) &&
               File.Exists(Path.Combine(path, GameExe)) &&
               Directory.Exists(Path.Combine(path, "Guns 'n Goblins_Data"));
    }

    private static string FindGameDirectory()
    {
        List<string> steamRoots = new List<string>();
        AddSteamRegistryPath(steamRoots, Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
        AddSteamRegistryPath(steamRoots, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
        AddSteamRegistryPath(steamRoots, Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

        foreach (string drive in Directory.GetLogicalDrives())
        {
            steamRoots.Add(Path.Combine(drive, "steam"));
            steamRoots.Add(Path.Combine(drive, "Steam"));
            steamRoots.Add(Path.Combine(drive, "SteamLibrary"));
            steamRoots.Add(Path.Combine(drive, "Program Files (x86)", "Steam"));
            steamRoots.Add(Path.Combine(drive, "Program Files", "Steam"));
        }

        HashSet<string> libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string root in steamRoots.Where(Directory.Exists))
        {
            libraries.Add(Path.GetFullPath(root));
            string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;

            string text = File.ReadAllText(vdf);
            foreach (Match match in Regex.Matches(text, "\\\"path\\\"\\s+\\\"([^\\\"]+)\\\""))
                libraries.Add(match.Groups[1].Value.Replace("\\\\", "\\"));
        }

        string current = AppDomain.CurrentDomain.BaseDirectory;
        if (IsGameDirectory(current)) return current.TrimEnd(Path.DirectorySeparatorChar);

        foreach (string library in libraries)
        {
            string candidate = Path.Combine(library, "steamapps", "common", GameFolder);
            if (IsGameDirectory(candidate)) return candidate;
        }
        return null;
    }

    private static void AddSteamRegistryPath(List<string> paths, RegistryKey hive, string keyPath, string valueName)
    {
        try
        {
            using (RegistryKey key = hive.OpenSubKey(keyPath))
            {
                string value = key == null ? null : key.GetValue(valueName) as string;
                if (!string.IsNullOrWhiteSpace(value)) paths.Add(value);
            }
        }
        catch { }
    }

    private static bool CloseRunningGame(bool silent)
    {
        Process[] games = Process.GetProcessesByName("Guns 'n Goblins");
        if (games.Length == 0) return true;

        if (!silent)
        {
            DialogResult answer = MessageBox.Show(
                "\u68C0\u6D4B\u5230\u6E38\u620F\u6B63\u5728\u8FD0\u884C\u3002\u5B89\u88C5\u5668\u9700\u8981\u5148\u6B63\u5E38\u5173\u95ED\u6E38\u620F\uFF0C\u662F\u5426\u7EE7\u7EED\uFF1F",
                Title,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return false;
        }

        foreach (Process game in games)
        {
            try
            {
                game.CloseMainWindow();
                if (!game.WaitForExit(10000)) return false;
            }
            catch { return false; }
        }
        return true;
    }

    private static byte[] ReadAndVerifyPackage(Package package)
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        using (Stream stream = assembly.GetManifestResourceStream(package.ResourceName))
        {
            if (stream == null) throw new InvalidDataException("\u5B89\u88C5\u5305\u8D44\u6E90\u7F3A\u5931\uFF1A" + package.ResourceName);
            using (MemoryStream buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                byte[] bytes = buffer.ToArray();
                using (SHA256 sha = SHA256.Create())
                {
                    string actual = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                    if (!string.Equals(actual, package.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("\u5B89\u88C5\u5305\u6821\u9A8C\u5931\u8D25\uFF1A" + package.ResourceName);
                }
                return bytes;
            }
        }
    }

    private static void InstallArchive(
        byte[] bytes,
        string gameRoot,
        string backupRoot,
        HashSet<string> backedUp,
        List<string> createdFiles)
    {
        string rootFull = Path.GetFullPath(gameRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using (MemoryStream memory = new MemoryStream(bytes, false))
        using (ZipArchive archive = new ZipArchive(memory, ZipArchiveMode.Read, false))
        {
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                string destination = Path.GetFullPath(Path.Combine(gameRoot, relative));
                if (!destination.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("\u5B89\u88C5\u5305\u5305\u542B\u4E0D\u5B89\u5168\u8DEF\u5F84\uFF1A" + entry.FullName);

                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(destination);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                if (File.Exists(destination))
                {
                    if (backedUp.Add(relative))
                    {
                        string backup = Path.Combine(backupRoot, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(backup));
                        File.Copy(destination, backup, true);
                    }
                }
                else
                {
                    createdFiles.Add(relative);
                }

                using (Stream input = entry.Open())
                using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
                    input.CopyTo(output);
            }
        }
    }

    private static void TryWriteFailureLog(string gameRoot, Exception ex)
    {
        try
        {
            File.WriteAllText(
                Path.Combine(gameRoot, "GNG_Chinese_Install.log"),
                "FAILED\r\n" + ex,
                new UTF8Encoding(true));
        }
        catch { }
    }
}

