using System;
using UnityEngine;

// The game clock. It only keeps time; SkyManager reads it and makes the sky follow.
// Put ONE of these on an object in the Core scene.
public class TimeManager : MonoBehaviour
{
    [Header("Passage of Time")]
    [Tooltip("How many REAL minutes one full in-game day lasts. 24 = one real second per game minute. 6 = a new day every 6 real minutes. Can be changed while playing.")]
    [SerializeField, Min(0.1f)] private float dayLengthInRealMinutes = 24f;
    [Tooltip("Freezes the clock (the sky freezes with it).")]
    [SerializeField] private bool paused = false;

    [Header("Start Time")]
    [SerializeField, Range(0, 23)] private int startHour = 5;
    [SerializeField, Range(0, 59)] private int startMinute = 0;

    [Header("Night (for other scripts: animals, spawners...)")]
    [Tooltip("IsNight is true from this hour...")]
    [SerializeField, Range(0f, 24f)] private float nightStartsAt = 20.5f;
    [Tooltip("...until this hour.")]
    [SerializeField, Range(0f, 24f)] private float nightEndsAt = 5.5f;

    private int minutes;
    private int hours;
    private int days;
    private float tempSecond;

    // ------------------------------------------------------------------
    // Events: other scripts can react to time passing, e.g.  timeManager.HourChanged += MyMethod;
    // ------------------------------------------------------------------
    public event Action<int> HourChanged;   // gives the new hour (0-23)
    public event Action<int> DayChanged;    // gives the new day number (starts at 0)

    public int Minutes => minutes;
    public int Hours => hours;
    public int Days => days;

    // Real seconds that one in-game minute takes (a day is 1440 game minutes)
    public float SecondsPerGameMinute => dayLengthInRealMinutes * 60f / 1440f;

    // The time as a smooth number of hours, e.g. 13.5 = 1:30 pm (includes the seconds in between)
    public float HourFloat => (hours * 60f + minutes + tempSecond / SecondsPerGameMinute) / 60f;

    // 0 = midnight, 0.25 = 6:00, 0.5 = noon, 0.75 = 18:00
    public float TimeOfDay01 => HourFloat / 24f;

    public bool IsNight
    {
        get
        {
            float h = HourFloat;
            return nightStartsAt > nightEndsAt
                ? (h >= nightStartsAt || h < nightEndsAt)   // night wraps past midnight
                : (h >= nightStartsAt && h < nightEndsAt);
        }
    }

    public float DayLengthInRealMinutes
    {
        get { return dayLengthInRealMinutes; }
        set { dayLengthInRealMinutes = Mathf.Max(0.1f, value); }
    }

    public bool Paused
    {
        get { return paused; }
        set { paused = value; }
    }

    // ------------------------------------------------------------------
    private void Awake()
    {
        hours = startHour;
        minutes = startMinute;
    }

    private void Update()
    {
        if (paused) return;

        tempSecond += Time.deltaTime;

        // A while loop (not an if) so very fast days can pass several minutes in one frame
        float step = SecondsPerGameMinute;
        while (tempSecond >= step)
        {
            tempSecond -= step;
            AdvanceMinute();
        }
    }

    private void AdvanceMinute()
    {
        minutes++;
        if (minutes < 60) return;

        minutes = 0;
        hours++;
        if (hours >= 24)
        {
            hours = 0;
            days++;
            DayChanged?.Invoke(days);
        }
        HourChanged?.Invoke(hours);
    }

    // Jump to a time, e.g. for a "sleep until morning" feature: timeManager.SetTime(6, 0);
    public void SetTime(int hour, int minute = 0)
    {
        hours = Mathf.Clamp(hour, 0, 23);
        minutes = Mathf.Clamp(minute, 0, 59);
        tempSecond = 0f;
        HourChanged?.Invoke(hours);
    }
}
