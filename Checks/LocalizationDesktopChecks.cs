using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Engine;
using KillerBench.Services;

internal static class LocalizationDesktopChecks
{
    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.GetSetting = _ => null;
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Initialize();
        LayoutDirection.Install();
        var window = new KillerBench.Shell.MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 2000, Top = SystemParameters.VirtualScreenTop
        };
        try
        {
            window.Show();
            var navigation = (ListBox)window.FindName("WorkspaceNavigation");
            var destinations = navigation.Items.OfType<ListBoxItem>().ToArray();
            var home = destinations.Single(item => Equals(item.Tag, "Overview"));
            var tools = destinations.Single(item => Equals(item.Tag, "Tools"));
            var historyPage = destinations.Single(item => Equals(item.Tag, "History"));
            var systemAreas = (ListBox)window.FindName("SystemAreas");
            var symptomChips = (ItemsControl)window.FindName("SymptomChips");
            var history = (ListBox)window.FindName("SessionHistory");
            var languageButton = (Button)window.FindName("LangButton");
            var languages = OpenLanguageMenu(languageButton);
            var localeNames = LanguageChoices(languages).Select(item => item.Tag.ToString() ?? "").ToArray();
            languages.IsOpen = false;
            Require(localeNames.Length == 30 && localeNames.Distinct().Count() == 30, "The language menu offers thirty distinct locales");

            // Arabic turns the window around; the welcome text in the evidence console reads with it.
            var evidenceBox = (TextBox)window.FindName("EvidenceBox");
            languages = OpenLanguageMenu(languageButton);
            LanguageChoices(languages).Single(item => item.Tag.ToString() == nameof(Locale.Ar)).IsChecked = true;
            languages.IsOpen = false;
            window.UpdateLayout();
            Require(window.FlowDirection == FlowDirection.RightToLeft, "Arabic turns the open window right to left");
            Require(evidenceBox.FlowDirection == FlowDirection.RightToLeft, "The Arabic welcome text in the evidence console reads right to left");
            languages = OpenLanguageMenu(languageButton);
            Require(languages.FlowDirection == FlowDirection.RightToLeft, "The language menu opens right to left in Arabic");
            LanguageChoices(languages).Single(item => item.Tag.ToString() == nameof(Locale.EnUS)).IsChecked = true;
            languages.IsOpen = false;
            window.UpdateLayout();
            Require(window.FlowDirection == FlowDirection.LeftToRight && evidenceBox.FlowDirection == FlowDirection.LeftToRight,
                "English turns the window and the welcome text back left to right");

            navigation.SelectedItem = tools;
            var loadSample = KillerBench.Shell.MainWindow.FindCardTile(window.BuildSessionSourcesCard(), "Str_Session_LoadSample");
            loadSample.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(history.Items.Count == 1, "Loading the built-in sample creates one history entry");

            string englishInvalidCode = (string)window.FindResource("Str_Tkp_EnterWindowsCode");
            int checkedLocales = 0;
            foreach (var locale in localeNames)
            {
                navigation.SelectedItem = home;
                systemAreas.SelectedIndex = -1;
                systemAreas.SelectedIndex = 0;
                window.UpdateLayout();

                languages = OpenLanguageMenu(languageButton);
                LanguageChoices(languages).Single(item => item.Tag.ToString() == locale).IsChecked = true;
                languages.IsOpen = false;
                window.UpdateLayout();

                var direction = LayoutDirection.For(LocaleManager.CultureFor(Enum.Parse<Locale>(locale)));
                Require(window.FlowDirection == direction, "The window reads " + direction + " in " + locale);
                Require(evidenceBox.FlowDirection == FlowDirection.LeftToRight, "Loaded evidence stays left to right in " + locale);
                foreach (var destination in destinations)
                    Require(destination.Content is Button button && Equals(AutomationProperties.GetName(button), window.FindResource("Str_Workspace_" + destination.Tag)),
                        $"The {destination.Tag} workspace tab follows {locale}");

                var title = (TextBlock)window.FindName("AreaTitle");
                var description = (TextBlock)window.FindName("AreaDescription");
                Require(title.IsVisible && title.Text == (string)window.FindResource("Str_Category_Diagnostics"),
                    "The area evidence title follows " + locale + $" (visible {title.IsVisible}, text '{title.Text}', output {((FrameworkElement)window.FindName("TerminalPanel")).IsVisible})");
                Require(description.IsVisible && description.Text == (string)window.FindResource("Str_Category_Diagnostics_Description"),
                    "The area evidence description follows " + locale);
                Require(((TextBlock)window.FindName("AreaState")).Text == (string)window.FindResource("Str_Workspace_NotChecked"),
                    "Changing language leaves the unrun area unchecked in " + locale);
                // The Home chips sit under the swapped-in details; Back brings them forward again.
                ((Button)window.FindName("OutputBackButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
                // The problem list is collapsed on Home (the machine parts are the buttons) but still feeds search and
                // shortcuts, so its first problem's title is read from the item the chip binds to.
                var symptom = symptomChips.Items[0];
                Require(symptom.GetType().GetProperty("Title")?.GetValue(symptom) as string == (string)window.FindResource("Str_Guided_Slow"),
                    "The Home symptom title follows " + locale);
                Require(((TextBlock)window.FindName("AreaSectionTitle")).Text == (string)window.FindResource("Str_Area_ChooseChecks") &&
                    Equals(((Button)window.FindName("ReviewAreaButton")).Content, window.FindResource("Str_Area_AllTools")),
                    "The rebuilt area-summary actions follow " + locale);

                navigation.SelectedItem = historyPage;
                window.UpdateLayout();
                Require(history.IsVisible && history.Items.Count == 1 &&
                    history.Items[0].ToString() == (string)window.FindResource("Str_Content_Load_sample"),
                    "The existing synthetic History entry follows " + locale);

                navigation.SelectedItem = tools;
                var categories = (ListBox)window.FindName("CategoryList");
                categories.SelectedIndex = 0;
                window.UpdateLayout();
                Require(((TextBlock)window.FindName("CategoryTitle")).Text == (string)window.FindResource("Str_Category_Diagnostics"), "Category follows " + locale);
                Require(AutomationProperties.GetName((Button)window.FindName("ExportReportButton")) == (string)window.FindResource("Str_ExportReport"), "Export accessible label follows " + locale);
                ((Expander)window.FindName("KnowledgeTools")).IsExpanded = true;
                ((TextBox)window.FindName("KnowledgeCode")).Text = "not-a-code";
                ((Button)window.FindName("KnowledgeRunButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                string status = Seen((TextBlock)window.FindName("StatusLabel"));
                Require(status == Plain("Str_Tkp_EnterWindowsCode"),"Windows code validation follows " + locale);
                Require(locale == "EnUS" || status != englishInvalidCode, "Non-English validation does not silently fall back in " + locale);
                categories.SelectedIndex = 3;
                ((TextBox)window.FindName("KnowledgeCode")).Text = "-1";
                ((Button)window.FindName("KnowledgeRunButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(Seen((TextBlock)window.FindName("StatusLabel")) == Plain("Str_Tkp_EnterDeviceCode"),"Device code validation follows " + locale);
                var report = new WorkflowResult(WorkflowKind.Privacy, "LANGUAGE-FIXTURE", DateTimeOffset.UtcNow,
                    "No issues detected in checked scopes", [new("Fixture", CheckState.Clear, "Read-only fixture")], [], "read-only");
                var render = typeof(KillerBench.Shell.MainWindow).GetMethod("RenderNamedWorkflowReport", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingMethodException("RenderNamedWorkflowReport");
                render.Invoke(window, [report, null]);
                window.UpdateLayout();
                Require(Descendants((FrameworkElement)window.FindName("ReportContent")).OfType<TextBlock>().Any(block => Seen(block) == Plain("Str_Guidance_Privacy")),
                    "Engine next-step guidance is localized in the real report in " + locale);
                Require(Descendants(window).OfType<Button>().Where(button => button.IsVisible).All(button => button.Content is not string text || !text.StartsWith("Str_", StringComparison.Ordinal)), "Visible buttons resolve keys in " + locale);
                checkedLocales++;
            }
            Require(checkedLocales == 30, "All thirty application locales were exercised");

            // A language change made on the Tools page retitles the area's check buttons and every tab, also between two
            // left-to-right languages.
            navigation.SelectedItem = tools;
            var areaChecks = (Panel)window.FindName("AreaMore");
            var checkTabs = (ListBox)window.FindName("CheckTabs");
            ((ListBox)window.FindName("CategoryList")).SelectedIndex = 0;
            checkTabs.SelectedIndex = 0;
            window.UpdateLayout();
            // Open one check so the row holds a check tab beside the area tab.
            Descendants(areaChecks).OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            foreach (string locale in new[] { nameof(Locale.De), nameof(Locale.Fr) })
            {
                languages = OpenLanguageMenu(languageButton);
                LanguageChoices(languages).Single(item => item.Tag.ToString() == locale).IsChecked = true;
                languages.IsOpen = false;
                for (int pass = 0; pass < 3; pass++) { window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); window.UpdateLayout(); }
                // Each tab's label follows the language: the area's name, then the opened check's.
                var tabs = checkTabs.Items.Cast<KillerBench.Shell.CheckTab>().ToArray();
                Require(tabs.Length == 2, $"The Tools page shows the area tab and one check tab in {locale}");
                foreach (var tab in tabs)
                {
                    string tabExpected = tab.Workflow is null ? (string)window.FindResource("Str_Category_Diagnostics")
                        : KillerBench.Controls.LocalizedText.Workflow(tab.Workflow.Kind);
                    string tabShown = checkTabs.ItemContainerGenerator.ContainerFromItem(tab) is DependencyObject container
                        ? Descendants(container).OfType<TextBlock>().SingleOrDefault(text => text.Name == "TabTitle")?.Text ?? "(no title)" : "(no tab)";
                    Require(tabShown == tabExpected, $"The Tools tabs follow {locale} without leaving the page (shown '{tabShown}', expected '{tabExpected}')");
                }
                // The area tab's check buttons follow it too.
                checkTabs.SelectedIndex = 0;
                window.UpdateLayout();
                string expected = KillerBench.Controls.LocalizedText.Workflow(WorkflowKind.CommonProblems);
                var row = Descendants(areaChecks).OfType<Button>().FirstOrDefault();
                // The button's first text that is not a private-use glyph is its title.
                string shown = row is null ? "(no row)" : Descendants(row).OfType<TextBlock>().Select(text => text.Text)
                    .FirstOrDefault(text => text.Length > 0 && text[0] < '') ?? "(no title)";
                Require(shown == expected, $"The area tab's check buttons follow {locale} without leaving the page (shown '{shown}', expected '{expected}')");
                checkTabs.SelectedIndex = 1;
                window.UpdateLayout();
            }
            Console.WriteLine("PASS: thirty locales through the language menu, window direction and the evidence console's direction, localized workspace tabs, Home area evidence and symptom chips, session history and Tools validation. No provider or repair ran.");
            return 0;
        }
        finally { window.Close(); application.Shutdown(); }
    }

    private static string Plain(string key) => KillerBench.Engine.Core.Checks.ReportLanguage.Plain((string)Application.Current.FindResource(key));

    // Without the marks that keep a name or a period in its place among words that read from right to left, and those between Thai words. Nobody sees them.
    private static string Seen(TextBlock block) => KillerBench.Engine.Core.Checks.ReportLanguage.Plain(block.Text);

    private static ContextMenu OpenLanguageMenu(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var menu = button.ContextMenu;
        Require(menu.IsOpen, "The language button opens its menu");
        return menu;
    }

    private static IEnumerable<RadioButton> LanguageChoices(ContextMenu menu) =>
        menu.Items.OfType<StackPanel>().Single().Children.OfType<StackPanel>()
            .SelectMany(column => column.Children.OfType<RadioButton>());

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
