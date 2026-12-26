using System;
using System.Collections.Generic;
using Timberborn.TimeSystem;

namespace FourSeasons.Core {
  /// <summary>
  /// The game's own time triggers, but run on the seasonal growth clock. A changing growth
  /// rate then needs no per-plant work: the clock moves faster or slower for all of them.
  /// </summary>
  public sealed class GrowthTriggerQueue {
    private readonly SortedDictionary<(double time, long id), GrowthTrigger> _queue = new();
    private readonly List<GrowthTrigger> _due = new();
    private readonly Func<double> _currentDay;
    private readonly SeasonCalendar _calendar;
    private long _nextId;

    public GrowthTriggerQueue(SeasonCalendar calendar, Func<double> currentDay) {
      _calendar = calendar;
      _currentDay = currentDay;
    }

    public double Clock => _calendar.GrowthClock(_currentDay());

    public double RealDaysUntil(double clock) => _calendar.DayAtGrowthClock(clock) - _currentDay();

    public ITimeTrigger Create(Action action, float delayInDays) => new GrowthTrigger(this, action, delayInDays);

    public void Tick() {
      var clock = Clock;
      foreach (var entry in _queue) {
        if (entry.Key.time > clock) break;
        _due.Add(entry.Value);
      }
      foreach (var trigger in _due) {
        // An earlier action this tick may have paused or finished this one.
        if (trigger.InProgress) trigger.Finish();
      }
      _due.Clear();
    }

    private (double, long) Enqueue(GrowthTrigger trigger, double time) {
      var key = (time, _nextId++);
      _queue.Add(key, trigger);
      return key;
    }

    private sealed class GrowthTrigger : ITimeTrigger {
      private readonly GrowthTriggerQueue _owner;
      private readonly Action _action;
      private readonly double _fullDelay;
      private double _delayLeft;
      private double _resumedAt;
      private (double, long) _key;

      public bool Finished { get; private set; }
      public bool InProgress { get; private set; }

      public GrowthTrigger(GrowthTriggerQueue owner, Action action, double fullDelay) {
        _owner = owner;
        _action = action;
        _fullDelay = fullDelay;
        _delayLeft = fullDelay;
      }

      private double GrowthLeft => InProgress ? _delayLeft - (_owner.Clock - _resumedAt) : _delayLeft;

      public float DaysLeft => InProgress ? (float) _owner.RealDaysUntil(_resumedAt + _delayLeft) : (float) _delayLeft;

      public float Progress => Finished ? 1f : (float) (1 - Math.Min(1, Math.Max(0, GrowthLeft / _fullDelay)));

      public void Reset() {
        Finished = false;
        Pause();
        _delayLeft = _fullDelay;
      }

      public void Resume() {
        if (InProgress || Finished) return;
        _resumedAt = _owner.Clock;
        _key = _owner.Enqueue(this, _resumedAt + _delayLeft);
        InProgress = true;
      }

      public void Pause() {
        if (!InProgress) return;
        _delayLeft = GrowthLeft;
        _owner._queue.Remove(_key);
        InProgress = false;
      }

      public void FastForwardProgress(float progress) {
        var wasInProgress = InProgress;
        Pause();
        _delayLeft -= _fullDelay * progress;
        if (_delayLeft <= 0) Finish();
        if (wasInProgress) Resume();
      }

      public void Finish() {
        if (Finished) return;
        if (InProgress) _owner._queue.Remove(_key);
        InProgress = false;
        Finished = true;
        _delayLeft = 0;
        _action();
      }
    }
  }
}
