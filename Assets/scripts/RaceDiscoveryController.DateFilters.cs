using System;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RaceDiscoveryController
{
    internal const int FirstCalendarYear = 1900;
    private const int LastCalendarYear = 2100, YearsPerDecade = 10;
    private static readonly CultureInfo DateCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly Color CalendarBackground = new Color32(242, 243, 245, 255);
    [SerializeField] private bool useNativeDatePicker = true;
    [SerializeField] private GameObject dateCalendar, calendarWeekdays;
    [SerializeField] private Button fromDateButton, toDateButton;
    [SerializeField] private Button calendarDismiss, calendarClose;
    [SerializeField] private Button calendarTitle, calendarClear, calendarToday;
    [SerializeField, HideInInspector] private Button calendarPrevious, calendarNext, calendarUsePeriod;
    [SerializeField] private Button[] calendarCells;
    private DateTime? draftFrom, draftTo;
    private DatePrecision draftFromPrecision, draftToPrecision;
    private DateTime calendarMonth;
    private int decadeStart;
    private bool pickingFrom;
    private static int nextNativeDateRequest;
    private int nativeDateRequest;
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void ErnyOpenRaceDatePicker(string receiver, int request, int from,
        int initial, int min, int max);
#endif
    public enum DatePrecision { Day, Month, Year }
    private enum CalendarView { Days, Months, Years, Decades }
    private CalendarView calendarView;

    public bool CreateEditableDateFilters()
    {
        if (dateCalendar != null) return false;
        Transform panel = filtersPanel.transform;
        fromDateButton = DateButton("From date", fromMonth, .075f, .46f);
        toDateButton = DateButton("To date", toMonth, .58f, .925f);
        dateCalendar = Box("Date Calendar", panel, 0, 0, 1, 1, null);
        var backdrop = Box("Dismiss calendar", dateCalendar.transform, 0, 0, 1, 1, Color.clear);
        calendarDismiss = backdrop.AddComponent<Button>();
        calendarDismiss.transition = Selectable.Transition.None;
        var card = Box("Calendar Panel", dateCalendar.transform, 0, 0, 1, 1, CalendarBackground);
        PlaceDateCalendar((RectTransform)card.transform, true);
        var grid = card.transform;
        calendarTitle = Button("Select month and year", grid, "", .035f, .85f, .965f, .97f);
        calendarWeekdays = Box("Weekdays", grid, .035f, .755f, .965f, .845f, null);
        string[] titles = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
        for (int i = 0; i < titles.Length; i++)
        {
            var title = Label(titles[i], calendarWeekdays.transform, i / 7f, 0, (i + 1) / 7f, 1);
            title.alignment = TextAnchor.MiddleCenter;
            title.resizeTextMaxSize = 48;
        }
        var dates = Box("Calendar Grid", grid, .035f, .16f, .965f, .755f, null);
        calendarCells = new Button[42];
        for (int i = 0; i < calendarCells.Length; i++)
            calendarCells[i] = Button("Date " + (i + 1), dates.transform, "", 0, 0, 1, 1);
        calendarClear = Button("Clear selected date", grid, "Clear", .045f, .03f, .32f, .14f);
        calendarToday = Button("Choose today", grid, "Today", .68f, .03f, .955f, .14f);
        StyleCalendar();
        var today = EventDateParser.Today;
        calendarMonth = new DateTime(today.Year, today.Month, 1);
        DrawCalendar();
        SetDraftDates(null, null);
        return true;

        Button DateButton(string name, Dropdown previous, float left, float right)
        {
            var control = Button(name, panel, name, left, .205f, right, .295f);
            var rect = (RectTransform)control.transform;
            var image = control.GetComponent<Image>();
            image.color = Color.white;
            image.sprite = fieldSprite;
            image.type = Image.Type.Sliced;
            if (previous != null)
            {
                var source = (RectTransform)previous.transform;
                Place(rect, source.anchorMin.x, source.anchorMin.y, source.anchorMax.x, source.anchorMax.y);
                rect.offsetMin = source.offsetMin;
                rect.offsetMax = source.offsetMax;
                if (previous.targetGraphic is Image background)
                {
                    image.sprite = background.sprite;
                    image.color = background.color;
                    image.type = background.type;
                }
                previous.gameObject.SetActive(false);
            }
            if (image.sprite == null) control.gameObject.AddComponent<Outline>().effectColor = Navy;
            var caption = control.GetComponentInChildren<Text>(true);
            Place(caption.rectTransform, .08f, .04f, .775f, .96f);
            caption.alignment = TextAnchor.MiddleLeft;

            var icon = Box("Calendar icon", rect, .82f, .35f, .92f, .65f, Navy);
            Box("Page", icon.transform, .13f, .14f, .87f, .68f, Color.white);
            Box("Left tab", icon.transform, .2f, .8f, .32f, 1.13f, Navy);
            Box("Right tab", icon.transform, .68f, .8f, .8f, 1.13f, Navy);
            foreach (var part in icon.GetComponentsInChildren<Image>(true)) part.raycastTarget = false;
            return control;
        }
    }

    private void BindDateFilters()
    {
        if (!CreateEditableDateFilters()) StyleCalendar();
        fromDateButton.onClick.AddListener(() => OpenDateCalendar(true));
        toDateButton.onClick.AddListener(() => OpenDateCalendar(false));
        calendarDismiss.onClick.AddListener(() => dateCalendar.SetActive(false));
        calendarClose.onClick.AddListener(() => dateCalendar.SetActive(false));
        calendarTitle.onClick.AddListener(() =>
        {
            if (calendarView == CalendarView.Months)
                decadeStart = calendarMonth.Year / YearsPerDecade * YearsPerDecade;
            calendarView = calendarView switch
            {
                CalendarView.Days => CalendarView.Months,
                CalendarView.Months => CalendarView.Years,
                CalendarView.Years => CalendarView.Decades,
                _ => CalendarView.Years
            };
            DrawCalendar();
        });
        calendarClear.onClick.AddListener(() => SetPickedDate(null));
        calendarToday.onClick.AddListener(() => SetPickedDate(EventDateParser.Today));
        for (int i = 0; i < calendarCells.Length; i++)
        {
            int index = i;
            calendarCells[i].onClick.AddListener(() => PickCalendarCell(index));
        }
        SetDraftDates(null, null);
    }

    private void OpenDateCalendar(bool from)
    {
        if (nativeDateRequest != 0) return;
        pickingFrom = from;
        if (TryOpenNativeDateCalendar()) return;
        OpenCustomDateCalendar();
    }

    private DateTime InitialPickerDate()
    {
        var day = (pickingFrom ? draftFrom ?? draftTo : draftTo ?? draftFrom) ?? EventDateParser.Today;
        var (min, max) = PickerBounds();
        return day < min ? min : day > max ? max : day;
    }

    private bool TryOpenNativeDateCalendar()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (!useNativeDatePicker) return false;
        var (min, max) = PickerBounds();
        var day = InitialPickerDate();
        nativeDateRequest = ++nextNativeDateRequest;
        try
        {
#if UNITY_ANDROID
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var picker = new AndroidJavaClass("com.blingar.ErnyRaceDatePicker");
            picker.CallStatic("open", activity, gameObject.name, nativeDateRequest, pickingFrom,
                DateKey(day), DateKey(min), DateKey(max));
#else
            ErnyOpenRaceDatePicker(gameObject.name, nativeDateRequest, pickingFrom ? 1 : 0, DateKey(day), DateKey(min), DateKey(max));
#endif
            return true;
        }
        catch (Exception ex)
        {
            nativeDateRequest = 0;
            Debug.LogWarning("Couldn't open the native race date picker: " + ex.Message);
        }
#endif
        return false;
    }

    private static int DateKey(DateTime day) => day.Year * 10000 + day.Month * 100 + day.Day;

    [UnityEngine.Scripting.Preserve]
    public void OnNativeRaceDatePicked(string response)
    {
        var parts = response.Split(':');
        if (parts.Length != 2 || nativeDateRequest == 0 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int request) ||
            request != nativeDateRequest) return;

        nativeDateRequest = 0;
        if (!isActiveAndEnabled || !filtersPanel.activeInHierarchy) return;
        if (parts[1] == "unavailable") OpenCustomDateCalendar();
        else if (parts[1] == "clear") SetPickedDate(null);
        else if (DateTime.TryParseExact(parts[1], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            SetPickedDate(date);
    }

    private void OpenCustomDateCalendar()
    {
        bool from = pickingFrom;
        calendarView = (from ? draftFromPrecision : draftToPrecision) == DatePrecision.Year
            ? CalendarView.Months : CalendarView.Days;
        var day = InitialPickerDate();
        calendarMonth = new DateTime(day.Year, day.Month, 1);
        PlaceDateCalendar((RectTransform)calendarTitle.transform.parent, from);
        dateCalendar.transform.SetAsLastSibling();
        dateCalendar.SetActive(true);
        DrawCalendar();
    }

    private void PlaceDateCalendar(RectTransform card, bool from)
    {
        const float height = .37f;
        var left = (RectTransform)fromDateButton.transform;
        var right = (RectTransform)toDateButton.transform;
        var field = from ? left : right;
        float bottom = Mathf.Min(field.anchorMax.y + .008f, .98f - height);
        Place(card, left.anchorMin.x, bottom, right.anchorMax.x, bottom + height);
        card.offsetMin = new Vector2(left.offsetMin.x, field.offsetMax.y);
        card.offsetMax = new Vector2(right.offsetMax.x, field.offsetMax.y);
    }

    private void StyleCalendar()
    {
        var card = calendarTitle.transform.parent;
        var background = card.GetComponent<Image>();
        background.color = CalendarBackground;
        background.sprite = GetDistancePill();
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 1.25f;
        if (card.TryGetComponent<Outline>(out var outline)) outline.enabled = false;
        if (calendarPrevious != null) calendarPrevious.gameObject.SetActive(false);
        if (calendarNext != null) calendarNext.gameObject.SetActive(false);
        if (calendarUsePeriod != null) calendarUsePeriod.gameObject.SetActive(false);
        var title = (RectTransform)calendarTitle.transform;
        Place(title, .04f, .85f, .59f, .97f);
        Place(calendarTitle.GetComponentInChildren<Text>(true).rectTransform, .03f, .02f, .87f, .98f);
        Style(calendarTitle, TextAnchor.MiddleLeft);
        Style(calendarClear, TextAnchor.MiddleLeft);
        Style(calendarToday, TextAnchor.MiddleRight);

        if (title.Find("Calendar dropdown caret") == null)
        {
            var arrow = raceType.transform.Find("v")?.GetComponent<Image>()
                ?? raceType.transform.Find("Arrow")?.GetComponent<Image>();
            if (arrow != null && arrow.sprite != null)
            {
                var caret = Box("Calendar dropdown caret", title, .73f, .34f, .78f, .66f, arrow.color).GetComponent<Image>();
                caret.sprite = arrow.sprite;
                caret.preserveAspect = true;
                caret.raycastTarget = false;
            }
            else
            {
                var caret = Label("\u25BC", title, .73f, .34f, .78f, .66f);
                caret.name = "Calendar dropdown caret";
                caret.alignment = TextAnchor.MiddleCenter;
                caret.resizeTextMinSize = 8;
            }
        }

        if (calendarClose == null)
            calendarClose = Button("Close calendar", card, "X", .90f, .84f, .98f, .98f);
        var hitArea = calendarClose.GetComponent<Image>();
        hitArea.sprite = null;
        hitArea.color = Color.clear;
        var closeIcon = calendarClose.transform.Find("Close icon")?.GetComponent<Image>();
        if (closeIcon == null)
        {
            closeIcon = Box("Close icon", calendarClose.transform, .27f, .25f, .89f, .87f, Red).GetComponent<Image>();
            closeIcon.transform.SetAsFirstSibling();
        }
        var original = closeFilters.GetComponent<Image>();
        closeIcon.sprite = original != null ? original.sprite : null;
        closeIcon.color = closeIcon.sprite != null ? original.color : Red;
        closeIcon.preserveAspect = true;
        closeIcon.raycastTarget = false;
        calendarClose.targetGraphic = closeIcon;
        var closeCaption = calendarClose.GetComponentInChildren<Text>(true);
        Place(closeCaption.rectTransform, .27f, .25f, .89f, .87f);
        closeCaption.gameObject.SetActive(closeIcon.sprite == null);

        static void Style(Button button, TextAnchor alignment)
        {
            button.GetComponent<Image>().color = Color.clear;
            var label = button.GetComponentInChildren<Text>(true);
            label.color = Red;
            label.alignment = alignment;
            button.targetGraphic = label;
        }
    }

    private DateTime CellDate(int index) => calendarMonth.AddDays(index - (int)calendarMonth.DayOfWeek);

    private (DateTime min, DateTime max) PickerBounds()
    {
        var min = !pickingFrom && draftFrom is DateTime from
            ? RunSignupRaceSearch.PeriodBound(from, draftFromPrecision, true) : new DateTime(FirstCalendarYear, 1, 1);
        var max = pickingFrom && draftTo is DateTime to
            ? RunSignupRaceSearch.PeriodBound(to, draftToPrecision, false) : new DateTime(LastCalendarYear, 12, 31);
        return (min, max);
    }

    private bool CanPick(DateTime date, DatePrecision precision = DatePrecision.Day)
    {
        var (min, max) = PickerBounds();
        var bound = RunSignupRaceSearch.PeriodBound(date, precision, pickingFrom);
        return bound >= min && bound <= max;
    }

    private void PickCalendarCell(int index)
    {
        switch (calendarView)
        {
            case CalendarView.Decades:
                decadeStart = FirstCalendarYear + index * YearsPerDecade;
                calendarView = CalendarView.Years;
                break;
            case CalendarView.Years:
                calendarMonth = new DateTime(decadeStart + index, calendarMonth.Month, 1);
                calendarView = CalendarView.Months;
                break;
            case CalendarView.Months:
                calendarMonth = new DateTime(calendarMonth.Year, index + 1, 1);
                calendarView = CalendarView.Days;
                break;
            default:
                SetPickedDate(CellDate(index));
                return;
        }
        DrawCalendar();
    }

    private void DrawCalendar()
    {
        var today = EventDateParser.Today;
        var selected = pickingFrom ? draftFrom : draftTo;
        var selectedPrecision = pickingFrom ? draftFromPrecision : draftToPrecision;
        var title = calendarTitle.GetComponentInChildren<Text>(true);
        title.text = calendarView switch
        {
            CalendarView.Months => calendarMonth.Year.ToString(DateCulture),
            CalendarView.Years => decadeStart + " - " + Math.Min(decadeStart + YearsPerDecade - 1, LastCalendarYear),
            CalendarView.Decades => "Choose a decade",
            _ => calendarMonth.ToString("MMMM yyyy", DateCulture)
        };
        var caret = calendarTitle.transform.Find("Calendar dropdown caret") as RectTransform;
        var heading = ((RectTransform)calendarTitle.transform).rect;
        if (caret != null && heading.width > 0)
        {
            float textEnd = Mathf.Min(title.preferredWidth + heading.height * .12f, title.rectTransform.rect.width);
            float left = title.rectTransform.anchorMin.x + textEnd / heading.width;
            Place(caret, left, .34f, left + heading.height * .44f / heading.width, .66f);
        }
        bool choosingDay = calendarView == CalendarView.Days;
        calendarWeekdays.SetActive(choosingDay);
        calendarToday.interactable = CanPick(today);

        int count = calendarView switch
        {
            CalendarView.Months => 12,
            CalendarView.Years => Math.Min(YearsPerDecade, LastCalendarYear - decadeStart + 1),
            CalendarView.Decades => (LastCalendarYear - FirstCalendarYear) / YearsPerDecade + 1,
            _ => 42
        };
        int columns = choosingDay ? 7 : calendarView == CalendarView.Decades ? 4 : 3;
        int rows = (count + columns - 1) / columns;
        for (int i = 0; i < calendarCells.Length; i++)
        {
            var cell = calendarCells[i];
            cell.gameObject.SetActive(i < count);
            if (i >= count) continue;
            int column = i % columns, row = i / columns;
            Place((RectTransform)cell.transform, column / (float)columns + .004f, 1 - (row + .96f) / rows,
                (column + 1) / (float)columns - .004f, 1 - (row + .04f) / rows);
            var day = CellDate(i);
            var active = selected is DateTime date && (calendarView switch
            {
                CalendarView.Months => selectedPrecision != DatePrecision.Year && calendarMonth.Year == date.Year && i + 1 == date.Month,
                CalendarView.Years => decadeStart + i == date.Year,
                CalendarView.Decades => FirstCalendarYear + i * YearsPerDecade == date.Year / YearsPerDecade * YearsPerDecade,
                _ => selectedPrecision == DatePrecision.Day && day == date
            });
            cell.interactable = !choosingDay || CanPick(day);
            cell.GetComponent<Image>().color = active ? new Color32(248, 233, 236, 255) : Color.clear;
            var label = cell.GetComponentInChildren<Text>(true);
            label.text = calendarView switch
            {
                CalendarView.Months => DateCulture.DateTimeFormat.GetAbbreviatedMonthName(i + 1),
                CalendarView.Years => (decadeStart + i).ToString(DateCulture),
                CalendarView.Decades => (FirstCalendarYear + i * YearsPerDecade).ToString(DateCulture) + "s",
                _ => day.Day.ToString(DateCulture)
            };
            label.resizeTextMaxSize = 55;
            label.color = active ? Red : cell.interactable && (!choosingDay || day.Month == calendarMonth.Month)
                ? Navy : new Color32(135, 142, 157, 255);
        }
    }

    private void SetPickedDate(DateTime? date, DatePrecision precision = DatePrecision.Day)
    {
        if (date.HasValue && !CanPick(date.Value, precision)) return;
        if (pickingFrom) SetDraftDates(date, draftTo, precision, draftToPrecision);
        else SetDraftDates(draftFrom, date, draftFromPrecision, precision);
    }

    private void SetDraftDates(DateTime? from, DateTime? to,
        DatePrecision fromPrecision = DatePrecision.Day, DatePrecision toPrecision = DatePrecision.Day)
    {
        nativeDateRequest = 0;
        draftFrom = from;
        draftTo = to;
        draftFromPrecision = fromPrecision;
        draftToPrecision = toPrecision;
        SetDateCaption(fromDateButton, from, fromPrecision);
        SetDateCaption(toDateButton, to, toPrecision);
        dateCalendar.SetActive(false);
    }

    private static void SetDateCaption(Button control, DateTime? date, DatePrecision precision)
    {
        var label = control.GetComponentInChildren<Text>(true);
        var format = precision == DatePrecision.Year ? "yyyy" : precision == DatePrecision.Month ? "MMM yyyy" : "MM/dd/yyyy";
        label.text = date?.ToString(format, DateCulture) ?? "Month";
        label.color = date.HasValue ? Navy : new Color(Navy.r, Navy.g, Navy.b, .65f);
    }
}
