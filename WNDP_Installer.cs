using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class WNDPInstaller
{
    private static Form form;
    private static Label subtitle;
    private static Label locationLabel;
    private static GroupBox optionsGroup;
    private static RadioButton both;
    private static RadioButton gui;
    private static RadioButton cli;
    private static TextBox destination;
    private static Label status;
    private static Button install;
    private static Button browse;
    private static Button cancel;
    private static ComboBox language;

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length > 0 && args[0].Equals("/install", StringComparison.OrdinalIgnoreCase))
        {
            string mode = args.Length > 1 ? args[1] : "both";
            string path = args.Length > 2 ? args[2] : DefaultPath();
            try { Install(mode, path); return 0; }
            catch (Exception ex) { MessageBox.Show(ex.Message, "WNDP Setup", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
        }
        Application.Run(BuildWindow());
        return 0;
    }

    private static string DefaultPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "WNDP");
    }

    private static Form BuildWindow()
    {
        form = new Form
        {
            Text = "WNDP Setup",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = true,
            ClientSize = new Size(610, 488),
            BackColor = Color.FromArgb(15, 18, 26),
            ForeColor = Color.FromArgb(235, 239, 247),
            Font = new Font("Segoe UI", 9F)
        };
        using (Stream iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WNDP.Icon.ico"))
        {
            if (iconStream == null) throw new InvalidOperationException("WNDP icon is missing from the installer.");
            form.Icon = new Icon(iconStream);
        }
        var header = new Label
        {
            Text = "WNDP · Windows NT Diagnostic Panel",
            Font = new Font("Segoe UI Semibold", 19F),
            ForeColor = Color.FromArgb(150, 181, 255),
            Location = new Point(29, 25),
            Size = new Size(430, 34)
        };
        form.Controls.Add(header);
        language = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(470, 27),
            Size = new Size(110, 28),
            BackColor = Color.FromArgb(28, 33, 44),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        language.Items.AddRange(new object[] { "Türkçe", "English" });
        language.SelectedIndex = 0;
        language.SelectedIndexChanged += delegate { UpdateLanguage(); };
        form.Controls.Add(language);
        subtitle = new Label
        {
            Text = "Choose which entry points to install. Diagnostics continue to run in PowerShell.",
            ForeColor = Color.FromArgb(164, 173, 190),
            Location = new Point(31, 66),
            Size = new Size(545, 25)
        };
        form.Controls.Add(subtitle);

        optionsGroup = new GroupBox
        {
            Text = "Installation options",
            Location = new Point(29, 110),
            Size = new Size(550, 160),
            ForeColor = Color.FromArgb(220, 226, 238),
            BackColor = form.BackColor
        };
        both = AddChoice(optionsGroup, "GUI + CLI", "Install the animated control panel and the original terminal console.", 28, true);
        gui = AddChoice(optionsGroup, "GUI", "Install the native panel and its PowerShell diagnostic engine.", 75, false);
        cli = AddChoice(optionsGroup, "CLI", "Install the original PowerShell console only.", 122, false);
        form.Controls.Add(optionsGroup);

        locationLabel = new Label
        {
            Text = "Install location",
            ForeColor = Color.FromArgb(164, 173, 190),
            Location = new Point(31, 290),
            Size = new Size(150, 21)
        };
        form.Controls.Add(locationLabel);
        destination = new TextBox
        {
            Text = DefaultPath(),
            Location = new Point(31, 316),
            Size = new Size(425, 29),
            BackColor = Color.FromArgb(28, 33, 44),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle
        };
        form.Controls.Add(destination);
        browse = new Button
        {
            Text = "Browse…",
            Location = new Point(467, 315),
            Size = new Size(112, 31),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(37, 43, 57),
            ForeColor = Color.White
        };
        browse.FlatAppearance.BorderColor = Color.FromArgb(70, 80, 100);
        browse.Click += delegate
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = IsTurkish() ? "Kurulum klasörünü seçin." : "Choose the installation folder.";
                dialog.SelectedPath = destination.Text;
                if (dialog.ShowDialog(form) == DialogResult.OK) destination.Text = dialog.SelectedPath;
            }
        };
        form.Controls.Add(browse);

        status = new Label
        {
            Text = "Creates Start Menu and Desktop shortcuts for the selected mode.",
            ForeColor = Color.FromArgb(131, 142, 163),
            Location = new Point(31, 369),
            Size = new Size(545, 23)
        };
        form.Controls.Add(status);
        install = new Button
        {
            Text = "Install",
            Location = new Point(425, 418),
            Size = new Size(154, 40),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(142, 174, 255),
            ForeColor = Color.FromArgb(18, 25, 38),
            Font = new Font("Segoe UI Semibold", 10F)
        };
        install.FlatAppearance.BorderSize = 0;
        install.Click += delegate
        {
            string mode = both.Checked ? "both" : gui.Checked ? "gui" : "cli";
            try
            {
                install.Enabled = false;
                status.Text = IsTurkish() ? mode.ToUpperInvariant() + " kuruluyor…" : "Installing " + mode.ToUpperInvariant() + "…";
                Application.DoEvents();
                Install(mode, destination.Text);
                status.Text = IsTurkish() ? "Kurulum tamamlandı." : "Installation complete.";
                MessageBox.Show(form,
                    (IsTurkish()
                        ? "WNDP şu konuma kuruldu:\r\n" + destination.Text + "\r\n\r\nTanılama motorunu çalıştırmak için PowerShell 7 (pwsh.exe) gereklidir."
                        : "WNDP was installed to:\r\n" + destination.Text + "\r\n\r\nPowerShell 7 (pwsh.exe) is required to run the diagnostic engine."),
                    IsTurkish() ? "Kurulum tamamlandı" : "Installation complete",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                form.Close();
            }
            catch (Exception ex)
            {
                status.Text = IsTurkish() ? "Kurulum başarısız." : "Installation failed.";
                MessageBox.Show(form, ex.Message, IsTurkish() ? "Kurulum başarısız" : "Installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                install.Enabled = true;
            }
        };
        form.Controls.Add(install);
        cancel = new Button
        {
            Text = "Cancel",
            Location = new Point(323, 418),
            Size = new Size(90, 40),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(37, 43, 57),
            ForeColor = Color.White
        };
        cancel.FlatAppearance.BorderColor = Color.FromArgb(70, 80, 100);
        cancel.Click += delegate { form.Close(); };
        form.Controls.Add(cancel);
        UpdateLanguage();
        return form;
    }

    private static bool IsTurkish()
    {
        return language == null || language.SelectedIndex == 0;
    }

    private static void UpdateLanguage()
    {
        bool tr = IsTurkish();
        form.Text = tr ? "WNDP Kurulumu" : "WNDP Setup";
        subtitle.Text = tr
            ? "Kurulum bileşenlerini seçin. Tanılama işlemleri PowerShell ile çalışır."
            : "Choose which entry points to install. Diagnostics continue to run in PowerShell.";
        optionsGroup.Text = tr ? "Kurulum seçenekleri" : "Installation options";
        both.Text = tr ? "GUI + CLI    Paneli ve komut satırı sürümünü kur." : "GUI + CLI    Install the panel and command-line version.";
        gui.Text = tr ? "GUI    Derlenmiş paneli ve PowerShell tanılama motorunu kur." : "GUI    Install the compiled panel and PowerShell diagnostic engine.";
        cli.Text = tr ? "CLI    Yalnızca komut satırı sürümünü kur." : "CLI    Install the command-line version only.";
        locationLabel.Text = tr ? "Kurulum konumu" : "Install location";
        browse.Text = tr ? "Gözat…" : "Browse…";
        status.Text = tr
            ? "Seçilen mod için Başlat menüsü ve masaüstü kısayolları oluşturulur."
            : "Creates Start Menu and Desktop shortcuts for the selected mode.";
        install.Text = tr ? "Kur" : "Install";
        cancel.Text = tr ? "İptal" : "Cancel";
    }

    private static RadioButton AddChoice(Control parent, string title, string description, int y, bool selected)
    {
        var radio = new RadioButton
        {
            Text = title + "    " + description,
            Location = new Point(20, y),
            Size = new Size(510, 37),
            Checked = selected,
            ForeColor = Color.FromArgb(230, 234, 242),
            BackColor = parent.BackColor,
            Font = new Font("Segoe UI", 9F)
        };
        parent.Controls.Add(radio);
        return radio;
    }

    private static void Install(string mode, string destinationPath)
    {
        if (mode != "both" && mode != "gui" && mode != "cli")
            throw new ArgumentException("Select GUI + CLI, GUI, or CLI.");
        if (String.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("An installation folder is required.");

        string root = Path.GetFullPath(destinationPath);
        Directory.CreateDirectory(root);
        bool includeGui = mode == "both" || mode == "gui";
        bool includeCli = mode == "both" || mode == "cli";
        Extract("WNDP.Icon.ico", Path.Combine(root, "WNDP.ico"));
        if (includeGui)
        {
            ArchivePowerShellGui(root);
            Extract("WNDP.Gui.exe",
                Path.Combine(root, "WNDP.exe"));
            Extract("WNDP.Backend.ps1",
                Path.Combine(root, "WNDP_Backend.ps1"));
            Extract("WNDP.Logo.png", Path.Combine(root, "WNDP.png"));
        }
        if (includeCli)
        {
            Extract("WNDP.Cli.ps1",
                Path.Combine(root, "WNDP_CLI.ps1"));
        }

        string shell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            @"System32\WindowsPowerShell\v1.0\powershell.exe");
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            "Programs", "WNDP");
        Directory.CreateDirectory(startMenu);
        string suffix = mode == "both" ? "" : mode == "gui" ? " (GUI)" : " (CLI)";
        if (includeGui)
        {
            string guiExecutable = Path.Combine(root, "WNDP.exe");
            CreateShortcut(Path.Combine(startMenu, "WNDP" + suffix + ".lnk"), guiExecutable, String.Empty, root);
            CreateShortcut(Path.Combine(desktop, "WNDP" + suffix + ".lnk"), guiExecutable, String.Empty, root);
        }

        if (includeCli)
        {
            string cliHost = FindPowerShell7() ?? shell;
            string cliArgs = "-NoLogo -NoProfile -ExecutionPolicy Bypass -NoExit -File \"" +
                Path.Combine(root, "WNDP_CLI.ps1") + "\"";
            CreateShortcut(Path.Combine(startMenu, "WNDP CLI.lnk"), cliHost, cliArgs, root);
            CreateShortcut(Path.Combine(desktop, "WNDP CLI.lnk"), cliHost, cliArgs, root);
        }
    }

    private static void ArchivePowerShellGui(string root)
    {
        string oldGui = Path.Combine(root, "WNDP_GUI.ps1");
        if (!File.Exists(oldGui)) return;
        string legacy = Path.Combine(root, "Legacy");
        Directory.CreateDirectory(legacy);
        string archivedGui = Path.Combine(legacy, "WNDP_GUI_PowerShell_legacy.ps1");
        if (File.Exists(archivedGui))
            throw new IOException("The previous PowerShell GUI is already archived: " + archivedGui);
        File.Move(oldGui, archivedGui);
    }

    private static string FindPowerShell7()
    {
        string candidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            @"PowerShell\7\pwsh.exe");
        if (File.Exists(candidate)) return candidate;
        string path = Environment.GetEnvironmentVariable("PATH") ?? String.Empty;
        foreach (string directory in path.Split(Path.PathSeparator))
        {
            if (String.IsNullOrWhiteSpace(directory)) continue;
            candidate = Path.Combine(directory.Trim('"'), "pwsh.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static void Extract(string name, string target)
    {
        using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (input == null) throw new InvalidOperationException("Installer payload is missing: " + name);
            using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
        }
    }

    private static void CreateShortcut(string path, string target, string arguments, string workingDirectory)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) throw new InvalidOperationException("Windows Script Host is unavailable.");
        object shell = Activator.CreateInstance(shellType);
        object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
        Type shortcutType = shortcut.GetType();
        shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
        shortcutType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
        shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDirectory });
        shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
            new object[] { Path.Combine(workingDirectory, "WNDP.ico") + ",0" });
        shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "WNDP (Windows NT Diagnostic Panel)" });
        shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        if (shortcut != null && System.Runtime.InteropServices.Marshal.IsComObject(shortcut))
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);
        if (shell != null && System.Runtime.InteropServices.Marshal.IsComObject(shell))
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
    }
}
