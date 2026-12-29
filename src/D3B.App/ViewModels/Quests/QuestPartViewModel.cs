using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Quests;

/// <summary>One thing an achievement asks for, under its row: a monster, or a quest that any of several may be (D647).</summary>
internal sealed partial class QuestPartViewModel : ObservableObject
{
    /// <summary>Gets the quests any of which meets it; none for a monster.</summary>
    public IReadOnlyList<int> Quests { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets how much of it the bot does.</summary>
    public QuestAutomation Automation { get; }

    /// <summary>Gets how much of it the bot does, in words.</summary>
    public string AutomationText { get; }

    /// <summary>Gets or sets whether it is met.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; set; }

    /// <summary>Gets or sets whether it is the step the character is at.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>Initializes a new instance of the <see cref="QuestPartViewModel"/> class.</summary>
    /// <param name="quests">The quests any of which meets it; none for a monster.</param>
    /// <param name="name">Its name.</param>
    /// <param name="automation">How much of it the bot does.</param>
    /// <param name="automationText">The same, in words.</param>
    public QuestPartViewModel(IReadOnlyList<int> quests, string name, QuestAutomation automation, string automationText)
    {
        Quests = quests;
        Name = name;
        Automation = automation;
        AutomationText = automationText;
    }
}
