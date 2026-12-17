using System.Collections.Generic;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Views.Query.Trace.SnapshotTree;

public static class SnapshotTreeConfigurationMenu
{
    private const string FieldRulesText = "Field Rules";

    private const string ClassRulesText = "Class Rules";

    private const string ClassText = "Class";

    private const string PositionText = "Position";

    private const string DisplayText = "Display";

    private const string DirectionText = "Direction";

    private const string OrdinalText = "Ordinal";

    private const string EditRulesText = "Edit Rules";

    private const string ApplyText = "Apply";

    private const string CancelText = "Cancel";

    private const string LocalFileText = "Local Definition File";

    private const string RemoveLineText = "Remove the Line";

    private const string CopyPathText = "Copy Path";

    private const string ReloadText = "Reload";

    private const string ClearText = "Clear";

    private const string CopyLayoutText = "Copy Layout";

    private const string FieldClassGroup = "Configuration Field Class";

    private const string PositionGroup = "Configuration Position";

    private const string DisplayGroup = "Configuration Display";

    private const string DirectionGroup = "Configuration Direction";

    private const string OrdinalGroup = "Configuration Ordinal";

    private const string NodeClassGroup = "Configuration Node Class";

    private const string DialogStyleKey = "DefaultContentDialogStyle";

    private const string MonospaceFontKey = "MonospaceFontFamily";

    public static MenuFlyout Create(SnapshotTreeConfigurationViewModel configuration, bool isTarget, XamlRoot root, Action copyLayout)
    {
        var menu = new MenuFlyout();

        if (isTarget && configuration.HasTarget)
        {
            menu.Items.Add(CreateHeading(configuration.Title, configuration.PlacementText));

            menu.Items.Add(new MenuFlyoutSeparator());

            if (configuration.HasField)
            {
                menu.Items.Add(CreateFieldMenu(configuration, root));
            }

            if (configuration.HasNodeClasses)
            {
                menu.Items.Add(CreateClassMenu(configuration));
            }

            menu.Items.Add(new MenuFlyoutSeparator());
        }

        menu.Items.Add(CreateFileMenu(configuration));

        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(MenuItems.Create(CopyLayoutText, copyLayout));

        return menu;
    }

    private static MenuFlyoutSubItem CreateFieldMenu(SnapshotTreeConfigurationViewModel configuration, XamlRoot root)
    {
        var menu = MenuItems.SubMenu(FieldRulesText,
                                     CreateHeading(configuration.FieldName, configuration.FieldSource),
                                     new MenuFlyoutSeparator(),
                                     CreateChoices(ClassText,
                                                   FieldClassGroup,
                                                   configuration.FieldClasses,
                                                   configuration.SelectedFieldClass,
                                                   c => configuration.SelectedFieldClass = c),
                                     CreateChoices(DisplayText,
                                                   DisplayGroup,
                                                   configuration.DisplayTypes,
                                                   configuration.SelectedDisplayType,
                                                   d => configuration.SelectedDisplayType = d),
                                     CreateDirectionMenu(configuration),
                                     CreateChoices(PositionText,
                                                   PositionGroup,
                                                   configuration.Positions,
                                                   configuration.SelectedPosition,
                                                   p => configuration.SelectedPosition = p),
                                     CreateChoices(OrdinalText,
                                                   OrdinalGroup,
                                                   configuration.Ordinals,
                                                   configuration.SelectedOrdinal,
                                                   o => configuration.SelectedOrdinal = o),
                                     new MenuFlyoutSeparator());

        AddOptions(menu, configuration.FieldOptions);

        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(MenuItems.Create(EditRulesText, () => EditRules(configuration, root)));

        return menu;
    }

    private static MenuFlyoutSubItem CreateDirectionMenu(SnapshotTreeConfigurationViewModel configuration)
    {
        var menu = CreateChoices(DirectionText,
                                 DirectionGroup,
                                 configuration.Directions,
                                 configuration.SelectedDirection,
                                 d => configuration.SelectedDirection = d);

        menu.IsEnabled = configuration.IsDirectionEnabled;

        return menu;
    }

    private static MenuFlyoutSubItem CreateClassMenu(SnapshotTreeConfigurationViewModel configuration)
    {
        var menu = MenuItems.SubMenu(ClassRulesText,
                                     CreateChoices(ClassText,
                                                   NodeClassGroup,
                                                   configuration.NodeClasses,
                                                   configuration.SelectedNodeClass,
                                                   c => configuration.SelectedNodeClass = c),
                                     new MenuFlyoutSeparator());

        AddOptions(menu, configuration.ClassOptions);

        return menu;
    }

    private static MenuFlyoutSubItem CreateFileMenu(SnapshotTreeConfigurationViewModel configuration)
    {
        var menu = MenuItems.SubMenu(LocalFileText);

        if (configuration is { HasError: true, Error: { } error })
        {
            menu.Items.Add(CreateHeading(error, string.Empty));

            menu.Items.Add(new MenuFlyoutSeparator());
        }

        foreach (var line in configuration.LocalLines)
        {
            menu.Items.Add(MenuItems.SubMenu(line, MenuItems.Create(RemoveLineText, () => configuration.RemoveLineCommand.Execute(line))));
        }

        if (configuration.LocalLines.Count > 0)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
        }

        menu.Items.Add(MenuItems.Create(CopyPathText, () => ClipboardText.Copy(configuration.FilePath)));

        menu.Items.Add(MenuItems.Create(ReloadText, () => configuration.ReloadCommand.Execute(null)));

        menu.Items.Add(MenuItems.Create(ClearText, () => configuration.ClearCommand.Execute(null)));

        return menu;
    }

    private static MenuFlyoutItem CreateHeading(string text, string detail)
        => new() { Text = text, KeyboardAcceleratorTextOverride = detail, IsEnabled = false };

    private static MenuFlyoutSubItem CreateChoices(string text, string group, List<string> choices, string? selected, Action<string> select)
    {
        var menu = new MenuFlyoutSubItem { Text = text };

        foreach (var choice in choices)
        {
            var item = new RadioMenuFlyoutItem { Text = choice, GroupName = group, IsChecked = choice == selected };

            item.Click += (_, _) => select(choice);

            menu.Items.Add(item);
        }

        return menu;
    }

    private static MenuFlyoutSubItem CreateChoices(string text,
                                                   string group,
                                                   List<SnapshotTreeRuleChoice> choices,
                                                   string? selected,
                                                   Action<string> select)
    {
        var menu = new MenuFlyoutSubItem { Text = text };

        foreach (var choice in choices)
        {
            var item = new RadioMenuFlyoutItem
            {
                Text = choice.Name,
                GroupName = group,
                IsChecked = choice.Name == selected,
                IsEnabled = choice.IsEnabled,
                KeyboardAcceleratorTextOverride = choice.Detail
            };

            item.Click += (_, _) => select(choice.Name);

            menu.Items.Add(item);
        }

        return menu;
    }

    private static void AddOptions(MenuFlyoutSubItem menu, List<SnapshotTreeRuleOption> options)
    {
        foreach (var option in options)
        {
            var item = MenuItems.Toggle(option.Name, option.IsChecked, isChecked => option.IsChecked = isChecked);

            item.KeyboardAcceleratorTextOverride = option.Source;

            menu.Items.Add(item);
        }
    }

    private static async void EditRules(SnapshotTreeConfigurationViewModel configuration, XamlRoot root)
    {
        var rules = new TextBox
        {
            Header = configuration.FieldName,
            Text = configuration.FieldRulesText,
            FontFamily = AppResources.Get<FontFamily>(MonospaceFontKey)
        };

        var dialog = new ContentDialog
        {
            Title = FieldRulesText,
            Content = rules,
            PrimaryButtonText = ApplyText,
            CloseButtonText = CancelText,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = root,
            Style = AppResources.Get<Style>(DialogStyleKey)
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        configuration.FieldRulesText = rules.Text;

        configuration.ApplyFieldRulesCommand.Execute(null);
    }
}
