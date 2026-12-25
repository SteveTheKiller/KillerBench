using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using KillerBench.Controls;
using KillerBench.Engine;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private static string AdvancedAreaTitle(DiagnosticArea area) => LocalizedText.Get(area.Scope switch
    {
        CommonDiagnosticScope.ScheduledTasks => "Str_Workflow_ScheduledTasks",
        CommonDiagnosticScope.ReliabilityHistory => "Str_Workflow_ReliabilityHistory",
        CommonDiagnosticScope.HardwareErrorHistory => "Str_Workflow_HardwareErrors",
        CommonDiagnosticScope.DriverInstallHistory => "Str_Workflow_DriverInstallHistory",
        CommonDiagnosticScope.SystemRestore => "Str_Workflow_SystemRestore",
        CommonDiagnosticScope.WindowsRecovery => "Str_Workflow_WindowsRecovery",
        CommonDiagnosticScope.Certificates => "Str_Workflow_Certificates",
        CommonDiagnosticScope.BackgroundTransfers => "Str_Workflow_BackgroundTransfers",
        _ => "Str_Advanced_Catalog_Area" + area.Scope
    });

    private static string AdvancedRecipeTitle(RepairRecipe recipe) => Repairs.ServiceName(recipe.Action) is { } service
        ? LocalizedText.Format("Str_Advanced_Catalog_Availability", LocalizedText.Of(service))
        : LocalizedText.Of(Repairs.Plan(recipe.Action).Title);

    /// <summary>What a repair changes, and what the report says when it worked, because that also names what wasn't tested. A service's own text says both already.</summary>
    private static string AdvancedRecipeEffects(RepairRecipe recipe)
    {
        string effects = LocalizedText.Of(recipe.Effects);
        return Repairs.ServiceName(recipe.Action) is null && Repairs.VerifiedStatus(recipe.Action) is { } worked
            ? effects + "\n" + LocalizedText.Format("Str_Common_Verifies", InWords(worked)) : effects;
    }

    private static string AdvancedGroupTitle(string area) => area switch
    {
        "Applications" => LocalizedText.Get("Str_Common_Applications"),
        "Audio" => LocalizedText.Get("Str_Workflow_Audio"),
        "Devices" => LocalizedText.Get("Str_Category_Devices"),
        "Network" => LocalizedText.Get("Str_Category_Network"),
        "Printing" => LocalizedText.Get("Str_Workflow_Printing"),
        "Security" => LocalizedText.Get("Str_Category_Security"),
        "Windows services" => LocalizedText.Get("Str_Workflow_Services"),
        "Storage" => LocalizedText.Get("Str_Category_Storage"),
        "Windows Update" => LocalizedText.Get("Str_Workflow_WindowsUpdate"),
        "Windows" => "Windows",
        "Backup" => LocalizedText.Get("Str_Advanced_Catalog_GroupBackup"),
        "Installation" => LocalizedText.Get("Str_Advanced_Catalog_GroupInstallation"),
        "Power" => LocalizedText.Get("Str_Advanced_Catalog_GroupPower"),
        "Remote access" => LocalizedText.Get("Str_Advanced_Catalog_GroupRemoteAccess"),
        "Time" => LocalizedText.Get("Str_Advanced_Catalog_GroupTime"),
        "Windows management" => LocalizedText.Get("Str_Advanced_Catalog_GroupWindowsManagement"),
        _ => LocalizedText.Get("Str_Advanced_Catalog_GroupOther")
    };

    private enum AdvancedCatalogCaption { AreaTitle, AreaAbout, RecipeTitle, RecipeAbout, GroupTitle }

    private sealed class AdvancedCatalogConverter(AdvancedCatalogCaption caption) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => caption switch
            {
                AdvancedCatalogCaption.AreaTitle when value is DiagnosticArea area => AdvancedAreaTitle(area),
                AdvancedCatalogCaption.AreaAbout when value is DiagnosticArea area => LocalizedText.Of(area.Description),
                AdvancedCatalogCaption.RecipeTitle when value is RepairRecipe recipe => AdvancedRecipeTitle(recipe),
                AdvancedCatalogCaption.RecipeAbout when value is RepairRecipe recipe => AdvancedRecipeEffects(recipe),
                AdvancedCatalogCaption.GroupTitle => AdvancedGroupTitle(value?.ToString() ?? ""),
                _ => Binding.DoNothing
            };

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => Binding.DoNothing;
    }

    private static DataTemplate AdvancedChecklistTemplate(bool recipe)
    {
        var row = new FrameworkElementFactory(typeof(System.Windows.Controls.CheckBox));
        row.SetBinding(System.Windows.Controls.ContentControl.ContentProperty, new Binding
        {
            Converter = new AdvancedCatalogConverter(recipe ? AdvancedCatalogCaption.RecipeTitle : AdvancedCatalogCaption.AreaTitle)
        });
        row.SetBinding(FrameworkElement.ToolTipProperty, new Binding
        {
            Converter = new AdvancedCatalogConverter(recipe ? AdvancedCatalogCaption.RecipeAbout : AdvancedCatalogCaption.AreaAbout)
        });
        row.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding("IsSelected")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.ListBoxItem), 1),
            Mode = BindingMode.TwoWay
        });
        return new DataTemplate { VisualTree = row };
    }

    private void ConfigureAdvancedChooserLabels()
    {
        DiagnosticAreaList.ItemTemplate = AdvancedChecklistTemplate(false);
        RecipeSelectionList.ItemTemplate = AdvancedChecklistTemplate(true);
        if (RecipeSelectionList.GroupStyle.Count == 0) return;
        var label = new FrameworkElementFactory(typeof(System.Windows.Controls.TextBlock));
        label.SetBinding(System.Windows.Controls.TextBlock.TextProperty,
            new Binding("Name") { Converter = new AdvancedCatalogConverter(AdvancedCatalogCaption.GroupTitle) });
        label.SetResourceReference(System.Windows.Controls.TextBlock.FontFamilyProperty, "UiFont");
        label.SetResourceReference(FrameworkElement.StyleProperty, "PageHeading");
        label.SetValue(System.Windows.Controls.TextBlock.FontSizeProperty, 11.0);
        label.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 7, 2, 3));
        RecipeSelectionList.GroupStyle[0].HeaderTemplate = new DataTemplate { VisualTree = label };
    }
    private void OnDiagnosticAreasChanged(object sender, RoutedEventArgs e)
    {
        if (DiagnosticAreaList is null || DiagnosticAreaSummary is null || FocusDiagnosticAreas is null || MainAutoRepair is null) return;
        bool focused = FocusDiagnosticAreas.IsChecked == true;
        DiagnosticAreaSummary.Visibility = focused ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticAreaList.Visibility = focused ? Visibility.Visible : Visibility.Collapsed;
        ShowDetailedDiagnosticAreas?.Visibility = focused ? Visibility.Visible : Visibility.Collapsed;
        if (focused && DiagnosticAreaList.ItemsSource is null)
            SetDiagnosticAreaChoices(false);
        if (focused && ReferenceEquals(sender, FocusDiagnosticAreas) && DiagnosticAreaList.SelectedItems.Count == 0)
            DiagnosticAreaList.SelectAll();
        if (focused) CustomizeRecipes?.IsChecked = false;
        MainAutoRepair.IsChecked = false;
        DiagnosticAreaSummary.Text = focused
            ? LocalizedText.Format("Str_Advanced_AreasSelected", DiagnosticAreaList.SelectedItems.Count)
            : LocalizedText.Get("Str_Advanced_FullSelected");
        RecipeSelectionList?.Visibility = focused ? Visibility.Collapsed : Visibility.Visible;
        CustomizeRecipes?.IsEnabled = !focused;
        OnWorkflowOptionsChanged(this, null);
    }

    private void OnDiagnosticDetailChanged(object sender, RoutedEventArgs e)
    {
        if (DiagnosticAreaList is null || ShowDetailedDiagnosticAreas is null) return;
        SetDiagnosticAreaChoices(ShowDetailedDiagnosticAreas.IsChecked == true);
        OnDiagnosticAreasChanged(sender, e);
    }

    private void SetDiagnosticAreaChoices(bool detailed)
    {
        DiagnosticAreaList.ItemsSource = detailed ? CommonDiagnosticCatalog.All : CommonDiagnosticCatalog.SummaryAreas;
        DiagnosticAreaList.SelectAll();
    }
    private void RefreshRecipeSelection()
    {
        if (RecipeSelectionPanel is null) return;
        bool common = MainWorkflow.SelectedItem is WorkflowDefinition { Kind: WorkflowKind.CommonProblems };
        RecipeSelectionPanel.Visibility = common ? Visibility.Visible : Visibility.Collapsed;
        if (RecipeSelectionList.ItemsSource is null)
        {
            var recipes = RecipeCatalog.ForWorkflow(WorkflowKind.CommonProblems).ToList();
            var view = new ListCollectionView(recipes);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(RepairRecipe.Area)));
            RecipeSelectionList.ItemsSource = view;
            RecipeSelectionList.SelectAll();
        }
        OnRecipeSelectionChanged(this, new RoutedEventArgs());
    }

    private void OnRecipeSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (RecipeSelectionSummary is null || RecipeSelectionList is null || CustomizeRecipes is null) return;
        bool showRecipes = CustomizeRecipes.IsChecked == true && FocusDiagnosticAreas?.IsChecked != true;
        RecipeSelectionList.Visibility = showRecipes ? Visibility.Visible : Visibility.Collapsed;
        RecipeActions.Visibility = RecipeSelectionList.Visibility;
        MainAutoRepair?.IsChecked = false;
        RefreshRecipeSelectionText();
    }

    private void RefreshRecipeSelectionText()
    {
        if (RecipeSelectionSummary is null || RecipeSelectionList is null || CustomizeRecipes is null) return;
        ConfigureAdvancedChooserLabels();
        if (FocusDiagnosticAreas?.IsChecked == true)
        {
            RecipeSelectionSummary.Text = LocalizedText.Get("Str_Advanced_RecipesExcluded");
            RecipeEffectsSummary?.Text = LocalizedText.Get("Str_Advanced_NoRepairs");
            return;
        }
        var ids = RecipeSelectionList.SelectedItems.Cast<RepairRecipe>().Select(recipe => recipe.Id).ToArray();
        var plan = RecipeCatalog.SelectForWorkflow(WorkflowKind.CommonProblems, ids);
        RecipeSelectionSummary.Text = CustomizeRecipes.IsChecked != true
            ? LocalizedText.Format("Str_Advanced_AllChecksSelected", CommonDiagnosticCatalog.All.Count,
                RecipeCatalog.ForWorkflow(WorkflowKind.CommonProblems).Count)
            : ids.Length == 0 ? LocalizedText.Get("Str_Advanced_NoRecipes")
            : LocalizedText.Format("Str_Advanced_RecipesSelected", ids.Length, plan.Count);
        if (RecipeEffectsSummary is not null)
        {
            var reviewed = CustomizeRecipes.IsChecked == true ? plan : RecipeCatalog.ForWorkflow(WorkflowKind.CommonProblems);
            RecipeEffectsSummary.Text = reviewed.Count == 0 ? LocalizedText.Get("Str_Advanced_NoRecipes") :
                LocalizedText.Get("Str_Advanced_ChecksOnly") + "\n\n" +
                string.Join("\n\n", reviewed.Select(recipe => AdvancedRecipeTitle(recipe) + "\n" + AdvancedRecipeEffects(recipe) + "\n" + NativeCapabilityLabel(recipe.Id)));
        }
    }

    private void OnSelectAllRecipes(object sender, RoutedEventArgs e)
    {
        RecipeSelectionList?.SelectAll();
        OnRecipeSelectionChanged(sender, e);
    }

    private void OnClearRecipes(object sender, RoutedEventArgs e)
    {
        RecipeSelectionList?.UnselectAll();
        OnRecipeSelectionChanged(sender, e);
    }
}
