using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;

namespace KillerBench.Shell;

/// <summary>A repair that was started and that nothing has confirmed, as History shows it.</summary>
/// <param name="About">When it was started, and what is in the way of looking at it.</param>
internal sealed record ReviewCard(string Title, string About)
{
    /// <summary>What the last look said.</summary>
    public UIElement? Answer { get; init; }
    /// <summary>The look proved it and closed its record, so nothing is left to do.</summary>
    public bool Confirmed { get; init; }
    /// <summary>It hasn't ended yet, so there is nothing to look at.</summary>
    public bool InUse { get; init; }
    /// <summary>It is being looked at right now. Then it can only be stopped.</summary>
    public bool Running { get; init; }
    /// <summary>False while anything runs.</summary>
    public bool Free { get; init; }
    public bool CanLook { get; init; }
    public bool CanClose { get; init; }
    public required Action Look { get; init; }
    public required Action Close { get; init; }
    public required Action Stop { get; init; }
}

// The Windows and the Linux window share this card. What stands on it comes from OpenRepairsView.cs and OpenRepairs.Linux.cs.
public partial class MainWindow
{
    /// <summary>What a look said, in the form of every other result, which says it in the window's language.</summary>
    private static Grid ReviewAnswer(CheckResult row, string title)
    {
        var answer = BuildResultsTable([row], name => name.Length > 0 ? name : title, detail => detail);
        answer.Margin = new Thickness(0, 10, 0, 0);
        return answer;
    }

    private static Border Review(ReviewCard card)
    {
        var body = new StackPanel();
        var name = Body(card.Title, 13, new Thickness(0, 0, 0, 2));
        name.FontWeight = FontWeights.SemiBold;
        body.Children.Add(name);
        body.Children.Add(Body(card.About, 12, new Thickness(0), "MutedTextBrush"));
        if (card.Answer is { } answer) body.Children.Add(answer);
        if (card.Confirmed) body.Children.Add(Body(LocalizedText.Get("Str_Review_Confirmed"), 13, new Thickness(0, 8, 0, 0), StatusBrush("StatusClearTextBrush")));
        if (card.Confirmed || card.InUse) return AreaCard(body);

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        void Add(string key, Action click, bool enabled = true)
        {
            var button = ResultsButton(LocalizedText.Get(key), "OutlineButton");
            button.Margin = new Thickness(0, 0, 8, 0);
            button.IsEnabled = enabled;
            AutomationProperties.SetName(button, LocalizedText.Get(key) + ": " + card.Title);
            button.Click += (_, _) => click();
            actions.Children.Add(button);
        }
        if (card.Running) Add("Str_Main_Stop", card.Stop);
        else
        {
            if (card.CanLook) Add("Str_Results_CheckAgain", card.Look, card.Free);
            if (card.CanClose)
            {
                Add("Str_Review_Close", card.Close, card.Free);
                body.Children.Add(Body(LocalizedText.Get("Str_Review_CloseNote"), 12, new Thickness(0, 8, 0, 0), "MutedTextBrush"));
            }
        }
        body.Children.Add(actions);
        return AreaCard(body);
    }
}
