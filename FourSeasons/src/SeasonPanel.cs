using System.Text;
using FourSeasons.Core;
using Timberborn.CoreUI;
using Timberborn.Debugging;
using Timberborn.Localization;
using Timberborn.QuickNotificationSystem;
using Timberborn.SingletonSystem;
using Timberborn.TimeSystem;
using Timberborn.TooltipSystem;
using Timberborn.UILayoutSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace FourSeasons {
  /// <summary>Shows the season next to the game's date and weather, using the same panel style.</summary>
  public class SeasonPanel : ILoadableSingleton {
    private readonly SeasonService _seasons;
    private readonly UILayout _uiLayout;
    private readonly VisualElementLoader _visualElementLoader;
    private readonly ITooltipRegistrar _tooltipRegistrar;
    private readonly QuickNotificationService _notifications;
    private readonly EventBus _eventBus;
    private readonly ILoc _loc;
    private VisualElement _root;
    private Label _text;

    public SeasonPanel(SeasonService seasons, UILayout uiLayout, VisualElementLoader visualElementLoader,
                       ITooltipRegistrar tooltipRegistrar, QuickNotificationService notifications,
                       EventBus eventBus, ILoc loc) {
      _seasons = seasons;
      _uiLayout = uiLayout;
      _visualElementLoader = visualElementLoader;
      _tooltipRegistrar = tooltipRegistrar;
      _notifications = notifications;
      _eventBus = eventBus;
      _loc = loc;
    }

    private string SeasonName => _loc.T("FourSeasons." + _seasons.Current);

    public void Load() {
      _root = _visualElementLoader.LoadVisualElement("Game/DatePanel");
      _text = _root.Q<Label>("Text");
      _tooltipRegistrar.Register(_root, GetTooltip);
      _eventBus.Register(this);
    }

    [OnEvent]
    public void OnShowPrimaryUI(ShowPrimaryUIEvent showPrimaryUIEvent) {
      _uiLayout.AddTopRight(_root, 7);
      UpdateText();
    }

    [OnEvent]
    public void OnDaytimeStart(DaytimeStartEvent daytimeStartEvent) {
      UpdateText();
      if (_seasons.DayOfSeason == 1) _notifications.SendNotification(_loc.T("FourSeasons.Started", SeasonName));
    }

    private void UpdateText() =>
        _text.text = _loc.T("FourSeasons.Panel", SeasonName, _seasons.DayOfSeason, _seasons.Calendar.SeasonLength);

    private string GetTooltip() {
      var effects = _seasons.CurrentEffects;
      var text = new StringBuilder(SeasonName);
      AddLine(text, "PlantGrowth", effects.PlantGrowth);
      AddLine(text, "RiverFlow", effects.RiverFlow);
      AddLine(text, "Hunger", effects.Hunger);
      AddLine(text, "Thirst", effects.Thirst);
      AddLine(text, "DroughtLength", effects.DroughtLength);
      AddLine(text, "BadtideLength", effects.BadtideLength);
      AddLine(text, "BadtideChance", effects.BadtideChance);
      return text.ToString();
    }

    private void AddLine(StringBuilder text, string effect, float multiplier) {
      var percent = Mathf.RoundToInt((multiplier - 1f) * 100f);
      if (percent != 0) text.Append($"\n{_loc.T("FourSeasons.Effect." + effect)}: {percent:+0;-0}%");
    }
  }

  /// <summary>Adds a button to the game's developer menu, for testing.</summary>
  public class SeasonDevModule : IDevModule {
    private readonly SeasonService _seasons;
    private readonly IDayNightCycle _dayNightCycle;

    public SeasonDevModule(SeasonService seasons, IDayNightCycle dayNightCycle) {
      _seasons = seasons;
      _dayNightCycle = dayNightCycle;
    }

    public DevModuleDefinition GetDefinition() =>
        new DevModuleDefinition.Builder().AddMethod(DevMethod.Create("Four Seasons: Skip to next season", Skip)).Build();

    private void Skip() {
      for (var days = _seasons.Calendar.SeasonLength - _seasons.DayOfSeason + 1; days > 0; days--)
        _dayNightCycle.SetTimeToNextDay();
    }
  }
}
