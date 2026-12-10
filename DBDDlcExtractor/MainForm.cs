using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

using LightWinUI3;

using static DBDDlcExtractor.Localization;






namespace DBDDlcExtractor
{
    public sealed class MainForm : LightForm
    {
        private DefaultFileProvider provider = null;
        private DlcCollector collector = null;
        private CancellationTokenSource extractionCancellation = null;
        private ContentLayout layout = ContentLayout.Legacy;
        private bool isOodleReady = false;
        private bool isUpdatingLayout = false;
        private bool isWorking = false;






        private static readonly ThemeMode[] themeModes = new ThemeMode[] { ThemeMode.Light, ThemeMode.Dark, ThemeMode.Black };


        private readonly LightLabel themeLabel = new LightLabel();
        private readonly LightComboBox themeBox = new LightComboBox();
        private readonly LightLabel languageLabel = new LightLabel();
        private readonly LightComboBox languageBox = new LightComboBox();


        private readonly LightCard gameCard = new LightCard();
        private readonly TableLayoutPanel gameGrid = FieldLayout.CreateGrid(2);
        private readonly LightLabel paksLabel = new LightLabel();
        private readonly LightTextBox paksBox = new LightTextBox();
        private readonly LightButton paksBrowseButton = new LightButton();
        private readonly LightLabel engineLabel = new LightLabel();
        private readonly LightComboBox engineBox = new LightComboBox();
        private readonly LightLabel aesLabel = new LightLabel();
        private readonly LightTextBox aesBox = new LightTextBox();
        private readonly HintLabel aesHint = new HintLabel();
        private readonly LightLabel mappingsLabel = new LightLabel();
        private readonly LightTextBox mappingsBox = new LightTextBox();
        private readonly LightButton mappingsBrowseButton = new LightButton();
        private readonly HintLabel mappingsHint = new HintLabel();
        private readonly LightButton loadButton = new LightButton();


        private readonly LightCard extractionCard = new LightCard();
        private readonly TableLayoutPanel extractionGrid = FieldLayout.CreateGrid(2);
        private readonly LightLabel layoutLabel = new LightLabel();
        private readonly LightComboBox layoutBox = new LightComboBox();
        private readonly HintLabel layoutHint = new HintLabel();
        private readonly LightLabel dlcLabel = new LightLabel();
        private readonly LightComboBox dlcBox = new LightComboBox();
        private readonly LightLabel depthLabel = new LightLabel();
        private readonly LightComboBox depthBox = new LightComboBox();
        private readonly LightCheckBox includeEngineCheckBox = new LightCheckBox();
        private readonly LightLabel outputLabel = new LightLabel();
        private readonly LightTextBox outputBox = new LightTextBox();
        private readonly LightButton outputBrowseButton = new LightButton();
        private readonly FlowLayoutPanel actionPanel = new FlowLayoutPanel();
        private readonly LightButton extractButton = new LightButton();
        private readonly LightButton cancelButton = new LightButton();
        private readonly LightButton openOutputButton = new LightButton();


        private readonly LightProgressBar progressBar = new LightProgressBar();
        private readonly LightLabel progressLabel = new LightLabel();
        private readonly LightInfoBar statusBar = new LightInfoBar();
        private readonly LightRichTextBox logBox = new LightRichTextBox();






        public MainForm()
        {
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Icon = LoadIcon();

            this.BuildControls();
            this.FillLists();
            this.HookEvents();
            this.ApplyMetrics();
            this.ApplyLanguage();
            this.SetBusy(false, false);

            this.SetStatus(InfoBarSeverity.Informational, T("Ready"));
            this.Log(T("Ready"));
        }


        private float ScaleFactor
        {
            get { return this.DeviceDpi / 96f; }
        }


        private int Dip(int value)
        {
            return (int)Math.Round(value * this.ScaleFactor);
        }


        private static Icon LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Icon.ico"))
            {
                return stream == null ? null : new Icon(stream);
            }
        }






        private void BuildControls()
        {
            float scale = this.ScaleFactor;


            this.themeLabel.TextLevel = TextLevel.Secondary;
            this.languageLabel.TextLevel = TextLevel.Secondary;


            this.gameCard.Controls.Add(this.gameGrid);
            this.gameCard.HeaderStyle = TextStyle.BodyStrong;

            this.engineBox.IsEditable = true;
            this.aesBox.PlaceholderText = "0x…";
            this.loadButton.Style = ButtonStyle.Accent;

            FieldLayout.AddBlock(this.gameGrid, FieldLayout.CreateField(this.paksLabel, this.paksBox, this.paksBrowseButton, null, scale), 0, 2, scale);
            FieldLayout.AddBlock(this.gameGrid, FieldLayout.CreateField(this.engineLabel, this.engineBox, null, null, scale), 0, 1, scale);
            FieldLayout.AddBlock(this.gameGrid, FieldLayout.CreateField(this.mappingsLabel, this.mappingsBox, this.mappingsBrowseButton, this.mappingsHint, scale), 1, 1, scale);
            FieldLayout.AddBlock(this.gameGrid, FieldLayout.CreateField(this.aesLabel, this.aesBox, this.loadButton, this.aesHint, scale), 0, 2, scale);


            this.extractionCard.Controls.Add(this.extractionGrid);
            this.extractionCard.HeaderStyle = TextStyle.BodyStrong;

            this.dlcBox.IsEditable = true;

            FieldLayout.AddBlock(this.extractionGrid, FieldLayout.CreateField(this.layoutLabel, this.layoutBox, null, this.layoutHint, scale), 0, 1, scale);
            FieldLayout.AddBlock(this.extractionGrid, FieldLayout.CreateField(this.dlcLabel, this.dlcBox, null, null, scale), 1, 1, scale);
            FieldLayout.AddBlock(this.extractionGrid, FieldLayout.CreateField(this.depthLabel, this.depthBox, null, null, scale), 0, 1, scale);
            FieldLayout.AddBlock(this.extractionGrid, FieldLayout.CreateField(this.outputLabel, this.outputBox, this.outputBrowseButton, null, scale), 1, 1, scale);

            this.includeEngineCheckBox.Anchor = AnchorStyles.Left;
            this.includeEngineCheckBox.Margin = new Padding(0, 0, 0, this.Dip(12));
            FieldLayout.AddBlock(this.extractionGrid, this.includeEngineCheckBox, 0, 2, scale);

            this.actionPanel.AutoSize = true;
            this.actionPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            this.actionPanel.WrapContents = false;
            this.actionPanel.BackColor = Color.Transparent;
            this.actionPanel.Anchor = AnchorStyles.Left;
            this.actionPanel.Margin = Padding.Empty;
            this.actionPanel.Controls.Add(this.extractButton);
            this.actionPanel.Controls.Add(this.cancelButton);
            this.actionPanel.Controls.Add(this.openOutputButton);
            FieldLayout.AddBlock(this.extractionGrid, this.actionPanel, 0, 2, scale);

            this.extractButton.Style = ButtonStyle.Accent;
            this.extractButton.Margin = Padding.Empty;
            this.cancelButton.Margin = new Padding(this.Dip(8), 0, 0, 0);
            this.openOutputButton.Margin = new Padding(this.Dip(8), 0, 0, 0);


            this.progressLabel.TextLevel = TextLevel.Secondary;
            this.progressLabel.AutoSize = false;
            this.progressLabel.AutoEllipsis = true;
            this.progressLabel.TextAlign = ContentAlignment.MiddleLeft;

            this.statusBar.IsClosable = false;

            this.logBox.ReadOnly = true;
            this.logBox.WordWrap = true;
            this.logBox.ScrollBars = RichTextBoxScrollBars.Vertical;


            this.Controls.Add(this.themeLabel);
            this.Controls.Add(this.themeBox);
            this.Controls.Add(this.languageLabel);
            this.Controls.Add(this.languageBox);
            this.Controls.Add(this.gameCard);
            this.Controls.Add(this.extractionCard);
            this.Controls.Add(this.progressBar);
            this.Controls.Add(this.progressLabel);
            this.Controls.Add(this.statusBar);
            this.Controls.Add(this.logBox);
        }


        /* Sizes in pixels for the current DPI, set again when the window moves to a monitor with another scale. */
        private void ApplyMetrics()
        {
            int fieldHeight = this.Dip(32);

            foreach (Control field in new Control[] { this.paksBox, this.aesBox, this.mappingsBox, this.outputBox })
                field.Height = fieldHeight;

            this.themeBox.Width = this.Dip(140);
            this.languageBox.Width = this.Dip(200);
            this.progressBar.Height = this.Dip(4);
            this.progressLabel.Height = this.Dip(20);
            this.statusBar.Height = this.Dip(48);
            this.gameCard.Padding = new Padding(this.Dip(20), this.Dip(16), this.Dip(20), this.Dip(8));
            this.extractionCard.Padding = new Padding(this.Dip(20), this.Dip(16), this.Dip(20), this.Dip(20));

            this.MinimumSize = new Size(this.Dip(760), this.Dip(860));
            if (this.IsHandleCreated == false)
                this.Size = new Size(this.Dip(940), this.Dip(960));
        }


        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            this.ApplyMetrics();
            this.ApplyLanguage();
        }


        /* Stacks the header, both cards, the progress row, the status bar and the log from top to bottom. */
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);


            Rectangle area = this.ClientRectangle;
            int margin = this.Dip(24);
            int gap = this.Dip(12);
            int left = area.Left + margin;
            int width = Math.Max(0, area.Width - margin * 2);
            int y = area.Top + this.Dip(16);


            /* The window title already names the tool, the top row holds the theme on the left and the language on the right. */
            this.languageBox.Location = new Point(left + width - this.languageBox.Width, y);
            this.languageLabel.Location = new Point(this.languageBox.Left - this.Dip(8) - this.languageLabel.Width, y + (this.languageBox.Height - this.languageLabel.Height) / 2);
            this.themeLabel.Location = new Point(left, y + (this.themeBox.Height - this.themeLabel.Height) / 2);
            this.themeBox.Location = new Point(this.themeLabel.Right + this.Dip(8), y);
            y = this.languageBox.Bottom + this.Dip(16);


            y = this.PlaceCard(this.gameCard, this.gameGrid, left, y, width) + gap;
            y = this.PlaceCard(this.extractionCard, this.extractionGrid, left, y, width) + gap;


            /* The progress row only takes space while something runs. */
            this.progressBar.Visible = this.isWorking;
            this.progressLabel.Visible = this.isWorking;

            if (this.isWorking)
            {
                this.progressBar.SetBounds(left, y, width, this.progressBar.Height);
                y = this.progressBar.Bottom + this.Dip(6);

                this.progressLabel.SetBounds(left, y, width, this.progressLabel.Height);
                y = this.progressLabel.Bottom + this.Dip(6);
            }

            this.statusBar.SetBounds(left, y, width, this.statusBar.Height);
            y = this.statusBar.Bottom + gap;

            this.logBox.SetBounds(left, y, width, Math.Max(this.Dip(80), area.Bottom - margin - y));
        }


        /* A card is as tall as its grid, which wraps its hints to the width it gets. */
        private int PlaceCard(LightCard card, TableLayoutPanel grid, int left, int top, int width)
        {
            card.SetBounds(left, top, width, card.Height);
            card.PerformLayout();
            card.Height = grid.Bottom + card.Padding.Bottom;

            return card.Bottom;
        }






        private void FillLists()
        {
            foreach (Language language in Languages)
                this.languageBox.Items.Add(language);

            this.languageBox.SelectedItem = Current;

            /* The theme picked last time, or the Windows setting, white or dark. */
            Theme.Mode = Settings.Theme ?? (Theme.IsSystemDark() ? ThemeMode.Dark : ThemeMode.Light);


            /* Several names share a value, only the first name of every value is listed. */
            IEnumerable<string> engineNames = Enum.GetValues(typeof(EGame)).Cast<EGame>().Distinct().Select(game => game.ToString());
            foreach (string engineName in engineNames)
                this.engineBox.Items.Add(engineName);
        }


        private void HookEvents()
        {
            this.themeBox.SelectedIndexChanged += ThemeBox_SelectedIndexChanged;
            this.languageBox.SelectedIndexChanged += LanguageBox_SelectedIndexChanged;
            this.engineBox.TextChanged += EngineBox_TextChanged;
            this.engineBox.SelectedIndexChanged += EngineBox_TextChanged;
            this.paksBox.TextChanged += PaksBox_TextChanged;
            this.layoutBox.SelectedIndexChanged += LayoutBox_SelectedIndexChanged;
            this.paksBrowseButton.Click += PaksBrowseButton_Click;
            this.mappingsBrowseButton.Click += MappingsBrowseButton_Click;
            this.outputBrowseButton.Click += OutputBrowseButton_Click;
            this.loadButton.Click += LoadButton_Click;
            this.extractButton.Click += ExtractButton_Click;
            this.cancelButton.Click += CancelButton_Click;
            this.openOutputButton.Click += OpenOutputButton_Click;
            this.gameGrid.SizeChanged += Grid_SizeChanged;
            this.extractionGrid.SizeChanged += Grid_SizeChanged;
            this.FormClosing += MainForm_FormClosing;
        }






        private void ApplyLanguage()
        {
            bool isRightToLeft = Current.IsRightToLeft;
            this.RightToLeft = isRightToLeft ? RightToLeft.Yes : RightToLeft.No;
            this.RightToLeftLayout = isRightToLeft;

            LightMessageBox.OkText = T("OK");
            LightMessageBox.YesText = T("Yes");
            LightMessageBox.NoText = T("No");
            LightMessageBox.CancelText = T("Cancel");


            this.Text = T("AppTitle");
            this.languageLabel.Text = T("Language");
            this.themeLabel.Text = T("Theme");

            this.themeBox.Items.Clear();
            this.themeBox.Items.Add(T("ThemeLight"));
            this.themeBox.Items.Add(T("ThemeDark"));
            this.themeBox.Items.Add(T("ThemeBlack"));
            this.themeBox.SelectedIndex = Array.IndexOf(themeModes, Theme.Mode);

            this.gameCard.Header = T("Game");
            this.paksLabel.Text = T("PaksFolder");
            this.engineLabel.Text = T("EngineVersion");
            this.aesLabel.Text = T("AesKey");
            this.aesHint.Text = T("AesHint");
            this.mappingsLabel.Text = T("Mappings");
            this.loadButton.Text = T("Load");

            this.extractionCard.Header = T("Extraction");
            this.layoutLabel.Text = T("Layout");
            this.dlcLabel.Text = T("DlcName");
            this.dlcBox.PlaceholderText = T(this.collector == null ? "DlcPlaceholderEmpty" : "DlcPlaceholder");
            this.depthLabel.Text = T("Depth");
            this.includeEngineCheckBox.Text = T("IncludeEngine");
            this.outputLabel.Text = T("OutputFolder");
            this.extractButton.Text = T("Extract");
            this.cancelButton.Text = T("Cancel");
            this.openOutputButton.Text = T("OpenOutput");

            foreach (LightButton browseButton in new LightButton[] { this.paksBrowseButton, this.mappingsBrowseButton, this.outputBrowseButton })
            {
                browseButton.Text = T("Browse");
                FieldLayout.FitWidth(browseButton, this.Dip(96));
            }

            foreach (LightButton button in new LightButton[] { this.loadButton, this.extractButton, this.cancelButton, this.openOutputButton })
                FieldLayout.FitWidth(button, this.Dip(120));

            FieldLayout.FitWidth(this.includeEngineCheckBox, 0);


            int depthIndex = this.depthBox.SelectedIndex >= 0 ? this.depthBox.SelectedIndex : 1;
            this.depthBox.Items.Clear();
            this.depthBox.Items.Add(T("Depth0"));
            this.depthBox.Items.Add(T("Depth1"));
            this.depthBox.Items.Add(T("DepthAll"));
            this.depthBox.SelectedIndex = depthIndex;


            this.isUpdatingLayout = true;
            this.layoutBox.Items.Clear();
            this.layoutBox.Items.Add(T("LayoutLegacy"));
            this.layoutBox.Items.Add(T("LayoutPlugins"));
            this.layoutBox.SelectedIndex = (int)this.layout;
            this.isUpdatingLayout = false;

            this.UpdateLayoutHint();
            this.UpdateMappingsHint();
            this.PerformLayout();
        }


        private void LanguageBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            Language language = this.languageBox.SelectedItem as Language;
            if (language == null || language == Current)
                return;

            Current = language;
            Settings.SetLanguage(language.Code);
            this.ApplyLanguage();
        }


        /* The list is filled again on every language change, only a different theme counts as a choice. */
        private void ThemeBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.themeBox.SelectedIndex < 0 || themeModes[this.themeBox.SelectedIndex] == Theme.Mode)
                return;

            Theme.Mode = themeModes[this.themeBox.SelectedIndex];
            Settings.SetTheme(Theme.Mode);
        }


        private void Grid_SizeChanged(object sender, EventArgs e)
        {
            this.PerformLayout();
        }






        private bool TryGetEngine(out EGame game)
        {
            return Enum.TryParse(this.engineBox.Text.Trim(), true, out game) && Enum.IsDefined(typeof(EGame), game);
        }


        private static bool IsUnrealEngine5(EGame game)
        {
            return game >= EGame.GAME_UE5_0;
        }


        /* Newer Unreal Engine 5 builds keep characters and cosmetics in plugins, Unreal Engine 4 builds in Data/Dlc. */
        private ContentLayout DefaultLayoutForEngine()
        {
            EGame game;
            return this.TryGetEngine(out game) && IsUnrealEngine5(game) ? ContentLayout.Plugins : ContentLayout.Legacy;
        }


        private void EngineBox_TextChanged(object sender, EventArgs e)
        {
            this.UpdateMappingsHint();
            this.UpdateLoadButton();
            this.SetLayout(this.DefaultLayoutForEngine());
        }


        private void PaksBox_TextChanged(object sender, EventArgs e)
        {
            this.UpdateLoadButton();
        }


        /* Archives can only be loaded once the paks folder and the engine version are known. */
        private void UpdateLoadButton()
        {
            EGame game;
            this.loadButton.Enabled = this.isWorking == false && Directory.Exists(this.paksBox.Text.Trim()) && this.TryGetEngine(out game);
        }


        private void UpdateMappingsHint()
        {
            EGame game;
            bool isUnrealEngine5 = this.TryGetEngine(out game) && IsUnrealEngine5(game);

            this.mappingsHint.Text = T(isUnrealEngine5 ? "MappingsRequired" : "MappingsNotNeeded");
            this.mappingsHint.IsHighlighted = isUnrealEngine5;
        }


        private void LayoutBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.layoutBox.SelectedIndex >= 0)
                this.SetLayout((ContentLayout)this.layoutBox.SelectedIndex);
        }


        private void SetLayout(ContentLayout newLayout)
        {
            if (this.isUpdatingLayout || (newLayout == this.layout && this.layoutBox.SelectedIndex == (int)newLayout))
                return;


            this.layout = newLayout;

            this.isUpdatingLayout = true;
            if (this.layoutBox.Items.Count > (int)newLayout)
                this.layoutBox.SelectedIndex = (int)newLayout;
            this.isUpdatingLayout = false;

            this.UpdateLayoutHint();
            this.RefreshDlcNames();
        }


        private void UpdateLayoutHint()
        {
            this.layoutHint.Text = T(this.layout == ContentLayout.Plugins ? "LayoutPluginsHint" : "LayoutLegacyHint");
        }


        private void RefreshDlcNames()
        {
            if (this.collector == null)
                return;


            string typedName = this.dlcBox.Text;

            this.dlcBox.Items.Clear();
            foreach (string dlcName in this.collector.FindDlcNames(this.layout))
                this.dlcBox.Items.Add(dlcName);

            this.dlcBox.Text = typedName;
            this.dlcBox.PlaceholderText = T("DlcPlaceholder");
            this.Log(T("DlcCodenamesFound", this.dlcBox.Items.Count));
        }






        private bool BrowseFolder(LightTextBox target, string description)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = description;
                dialog.UseDescriptionForTitle = true;
                dialog.ShowNewFolderButton = true;

                if (Directory.Exists(target.Text))
                    dialog.InitialDirectory = target.Text;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return false;

                target.Text = dialog.SelectedPath;
                return true;
            }
        }


        private void PaksBrowseButton_Click(object sender, EventArgs e)
        {
            this.BrowseFolder(this.paksBox, T("SelectPaksFolder"));
        }


        private void OutputBrowseButton_Click(object sender, EventArgs e)
        {
            this.BrowseFolder(this.outputBox, T("SelectOutputFolder"));
        }


        private void MappingsBrowseButton_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = $"{T("MappingsFilter")} (*.usmap)|*.usmap|*.*|*.*";

                if (File.Exists(this.mappingsBox.Text))
                    dialog.InitialDirectory = Path.GetDirectoryName(this.mappingsBox.Text);

                if (dialog.ShowDialog(this) == DialogResult.OK)
                    this.mappingsBox.Text = dialog.FileName;
            }
        }


        /* "<output>/DBDCharacters_K10" for "DBDCharacters/K10", so every DLC gets one folder. */
        private string OutputFolderFor(string dlcName)
        {
            return Path.Combine(this.outputBox.Text.Trim(), dlcName.Replace('\\', '/').Trim('/').Replace('/', '_'));
        }


        private void OpenOutputButton_Click(object sender, EventArgs e)
        {
            string directory = this.OutputFolderFor(this.dlcBox.Text.Trim());

            if (Directory.Exists(directory) == false)
                directory = this.outputBox.Text.Trim();

            if (Directory.Exists(directory))
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = directory;
                startInfo.UseShellExecute = true;
                Process.Start(startInfo);
            }
        }






        private async void LoadButton_Click(object sender, EventArgs e)
        {
            await this.LoadArchivesAsync();
        }


        private async Task LoadArchivesAsync()
        {
            string paksDirectory = this.paksBox.Text.Trim();
            if (Directory.Exists(paksDirectory) == false)
            {
                this.ShowError(T("ErrorPaksFolder"));
                return;
            }

            EGame game;
            if (this.TryGetEngine(out game) == false)
            {
                this.ShowError(T("Error", this.engineBox.Text));
                return;
            }


            string mappingsPath = this.mappingsBox.Text.Trim();
            string aesKey = this.aesBox.Text.Trim();

            /* Unreal Engine 5 builds use unversioned properties, their assets can't be read without mappings. */
            if (IsUnrealEngine5(game) && File.Exists(mappingsPath) == false)
            {
                this.ShowError(T("ErrorNoMappings"));
                return;
            }


            this.SetBusy(true, false);

            try
            {
                if (this.isOodleReady == false)
                    this.isOodleReady = await Oodle.EnsureInitializedAsync(this.Log);

                this.Log(T("Loading"));
                this.SetStatus(InfoBarSeverity.Informational, T("Loading"));


                if (this.provider != null)
                    this.provider.Dispose();

                this.provider = null;
                this.collector = null;


                DefaultFileProvider newProvider = null;
                DlcCollector newCollector = await Task.Run(() =>
                {
                    newProvider = new DefaultFileProvider(paksDirectory, SearchOption.AllDirectories, new VersionContainer(game), StringComparer.OrdinalIgnoreCase);

                    if (mappingsPath.Length > 0)
                    {
                        try
                        {
                            Mappings.Load(newProvider, mappingsPath);
                            this.Log(T("MappingsLoaded", Path.GetFileName(mappingsPath)));
                        }
                        catch (Exception ex)
                        {
                            this.Log(T("MappingsFailed", ex.Message));
                        }
                    }

                    newProvider.Initialize();

                    if (aesKey.Length > 0)
                    {
                        try
                        {
                            newProvider.SubmitKey(new FGuid(), new FAesKey(aesKey));
                        }
                        catch (Exception ex)
                        {
                            this.Log(T("AesRejected", ex.Message));
                        }
                    }

                    newProvider.Mount();
                    return new DlcCollector(newProvider);
                });


                this.provider = newProvider;

                /* Archives without a single file count as not loaded, extraction stays locked. */
                if (newCollector.FileCount == 0)
                {
                    this.Log(T("NothingLoaded"));
                    this.SetStatus(InfoBarSeverity.Warning, T("NothingLoaded"));
                    return;
                }


                this.collector = newCollector;
                this.Log(T("Loaded", newCollector.FileCount));
                this.SetStatus(InfoBarSeverity.Success, T("Loaded", newCollector.FileCount));
                this.RefreshDlcNames();
            }
            catch (Exception ex)
            {
                this.Log(T("Error", ex.Message));
                this.SetStatus(InfoBarSeverity.Error, T("Error", ex.Message));
            }
            finally
            {
                this.SetBusy(false, false);
            }
        }






        private async void ExtractButton_Click(object sender, EventArgs e)
        {
            await this.ExtractAsync();
        }


        private async Task ExtractAsync()
        {
            if (this.collector == null)
                return;


            string dlcName = this.dlcBox.Text.Trim();
            if (dlcName.Length == 0)
            {
                this.ShowError(T("ErrorNoName"));
                return;
            }

            List<string> dlcFiles = this.collector.FindDlcFiles(dlcName, this.layout);
            if (dlcFiles.Count == 0)
            {
                this.Log(T("DlcNotFound", dlcName));
                this.SetStatus(InfoBarSeverity.Warning, T("DlcNotFound", dlcName));
                return;
            }

            /* The output folder is only asked for when the field is empty or doesn't hold a full path, a missing folder is created. */
            if (Path.IsPathFullyQualified(this.outputBox.Text.Trim()) == false && this.BrowseFolder(this.outputBox, T("SelectOutputFolder")) == false)
                return;


            int maxDepth = this.depthBox.SelectedIndex == 0 ? 0 : this.depthBox.SelectedIndex == 2 ? -1 : 1;
            bool includeEngine = this.includeEngineCheckBox.Checked;
            string outputDirectory = this.OutputFolderFor(dlcName);
            DlcCollector activeCollector = this.collector;

            this.Log(T("DlcFound", dlcFiles.Count, dlcName));
            this.Log(T("Extracting", outputDirectory));
            this.SetStatus(InfoBarSeverity.Informational, T("Extracting", outputDirectory));


            this.extractionCancellation = new CancellationTokenSource();
            CancellationToken token = this.extractionCancellation.Token;
            Progress<ExtractionProgress> progress = new Progress<ExtractionProgress>(Extraction_ProgressChanged);

            this.SetBusy(true, true);

            try
            {
                ExtractionResult result = await Task.Run(() => activeCollector.Extract(dlcFiles, outputDirectory, maxDepth, includeEngine, progress, token));
                result.WriteManifest(outputDirectory, dlcName, maxDepth);


                string summary = T("Done", result.DlcFiles.Count, result.ReferencedFiles.Count, result.FilesWritten);

                if (result.WasCancelled)
                    this.Log(T("Cancelled"));

                this.Log(summary);

                if (result.Failed.Count > 0)
                    this.Log(T("FailedFiles", result.Failed.Count));


                if (result.WasCancelled)
                    this.SetStatus(InfoBarSeverity.Warning, T("Cancelled") + " " + summary);
                else if (result.Failed.Count > 0)
                    this.SetStatus(InfoBarSeverity.Warning, summary + " " + T("FailedFiles", result.Failed.Count));
                else
                    this.SetStatus(InfoBarSeverity.Success, summary);
            }
            catch (Exception ex)
            {
                this.Log(T("Error", ex.Message));
                this.SetStatus(InfoBarSeverity.Error, T("Error", ex.Message));
            }
            finally
            {
                this.extractionCancellation.Dispose();
                this.extractionCancellation = null;
                this.SetBusy(false, false);
            }
        }


        private void Extraction_ProgressChanged(ExtractionProgress progress)
        {
            this.progressLabel.Text = T("Progress", progress.PackagesRead, progress.FilesWritten, progress.Queued);
        }


        private void CancelButton_Click(object sender, EventArgs e)
        {
            if (this.extractionCancellation != null)
                this.extractionCancellation.Cancel();
        }


        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (this.extractionCancellation != null)
                this.extractionCancellation.Cancel();
        }






        /*
            * Everything is locked while archives load, only Cancel stays available while extracting.
            * The extraction section opens only once archives were mounted with files in them.
        */
        private void SetBusy(bool busy, bool canCancel)
        {
            this.isWorking = busy;


            Control[] gameInputs = new Control[]
            {
                this.themeBox, this.languageBox, this.paksBox, this.paksBrowseButton, this.engineBox, this.aesBox, this.mappingsBox, this.mappingsBrowseButton, this.loadButton
            };

            Control[] extractionInputs = new Control[]
            {
                this.layoutBox, this.dlcBox, this.depthBox, this.includeEngineCheckBox, this.outputBox, this.outputBrowseButton, this.extractButton, this.openOutputButton
            };

            foreach (Control input in gameInputs)
                input.Enabled = busy == false;

            bool isLoaded = this.collector != null;
            foreach (Control input in extractionInputs)
                input.Enabled = busy == false && isLoaded;


            this.cancelButton.Enabled = busy && canCancel;
            this.UpdateLoadButton();
            this.progressBar.IsIndeterminate = busy;
            this.progressBar.Value = 0;
            this.UseWaitCursor = busy && canCancel == false;

            if (busy == false)
                this.progressLabel.Text = "";

            this.PerformLayout();
        }


        private void SetStatus(InfoBarSeverity severity, string message)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => this.SetStatus(severity, message)));
                return;
            }

            this.statusBar.Severity = severity;
            this.statusBar.Message = message;
        }


        private void Log(string message)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => this.Log(message)));
                return;
            }

            this.logBox.RichTextBox.AppendText($"[{DateTime.Now.ToString("HH:mm:ss")}] {message}{Environment.NewLine}");
        }


        private void ShowError(string message)
        {
            LightMessageBox.Show(this, message, T("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
