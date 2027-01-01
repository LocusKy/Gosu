using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class SongBrowser
{
    const float LevelPitch = 78;
    const float OpenHeight = LevelPitch * SongChart.LevelCount;
    readonly TextMeshProUGUI[] songLabels = new TextMeshProUGUI[SongChart.LevelCount];
    readonly TextMeshProUGUI[] artistLabels = new TextMeshProUGUI[SongChart.LevelCount];
    readonly TextMeshProUGUI[] levelNames = new TextMeshProUGUI[SongChart.LevelCount];
    RectTransform choices;
    TextMeshProUGUI chosenLevel;
    readonly TextMeshProUGUI[] counts = new TextMeshProUGUI[3];

    CanvasGroup choiceInput;
    bool expanded;
    float reveal;

    void ShowCounts(System.Collections.Generic.List<SongChart.Item> notes)
    {
        int sliders = 0, fakes = 0;
        if (notes != null)
            foreach (var note in notes)
            {
                if (note.fake) fakes++;
                else if (note.duration > 0) sliders++;
            }
        string pending = ratingFailed ? "-" : "...";
        counts[0].text = notes == null ? pending : (notes.Count - sliders - fakes).ToString();
        counts[1].text = notes == null ? pending : sliders.ToString();
        counts[2].text = notes == null ? pending : fakes.ToString();
    }

    void BuildDifficulty(TMP_FontAsset heading)
    {
        Text(layout, "DIFFICULTY", -655, -327, 202, 18, GosuPalette.Gold, true);
        chosenLevel = Text(layout, "", -655, -363, 202, 35, Lilac, true, heading);
        string[] labels = { "CIRCLES", "SLIDERS", "FAKES" };
        for (int i = 0; i < labels.Length; i++)
        {
            float x = -462 + i * 163;
            Panel(x - 86, -348, 2, 55, (Color)Muted * .35f);
            Text(layout, labels[i], x, -327, 144, 18, Muted);
            counts[i] = Text(layout, "", x, -363, 144, 32, Color.white, false, heading);
            counts[i].name = labels[i] + " count";
        }

        choices = Box(scroll.content, "Difficulties", 0, 0, 840, 0);
        choices.anchorMin = choices.anchorMax = choices.pivot = new Vector2(.5f, 1);
        choices.gameObject.AddComponent<RectMask2D>();
        choiceInput = choices.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < levels.Length; i++)
        {
            int index = i;
            string name = ((Difficulty)i).ToString();
            var row = levels[i] = Control(name, 37, 0, 716, 64, false, () => SetLevel(index), choices);
            var rect = row.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(37, -(i + .5f) * LevelPitch);
            songLabels[i] = Text(row.transform, "", -148, 11, 355, 22, Color.white, true);
            artistLabels[i] = Text(row.transform, "", -148, -13, 355, 18, Muted, true);
            artistLabels[i].richText = false;
            artistLabels[i].fontSizeMin = 16;
            songLabels[i].richText = false;
            songLabels[i].fontSizeMin = 18;
            levelNames[i] = Text(row.transform, name, 111, 0, 142, 25, Lilac, false, heading);
            levelStars[i] = Text(row.transform, "", 257, 0, 139, 21, GosuPalette.Gold);
            levelStars[i].name = name + " rating";
        }
        choices.gameObject.SetActive(false);
    }

    void ToggleSong(int id)
    {
        bool open = current != id || !expanded;
        Select(id);
        Expand(open);
    }

    void Expand(bool open)
    {
        expanded = open;
        scroll.StopMovement();
        choiceInput.interactable = choiceInput.blocksRaycasts = open;
        choices.gameObject.SetActive(open || reveal > 0);
        if (GosuSettings.Current.reduced)
        {
            reveal = open ? 1 : 0;
            Position();
        }
    }

    void AnimateDifficulty()
    {
        float target = expanded ? 1 : 0;
        if (reveal == target) return;
        reveal = Mathf.MoveTowards(reveal, target, Time.unscaledDeltaTime / .23f);
        Position();
    }

    void Position()
    {
        float gap = OpenHeight * Mathf.SmoothStep(0, 1, reveal);
        int selected = System.Array.IndexOf(order, current);
        float top = selected * Pitch;
        choices.sizeDelta = new Vector2(840, gap);
        choices.anchoredPosition = Vector2.down * (top + Pitch);
        if (!expanded && reveal == 0) choices.gameObject.SetActive(false);
        float height = Mathf.Max(560, order.Length * Pitch + 5 + gap);
        scroll.content.sizeDelta = new Vector2(866, height);
        thumb.sizeDelta = new Vector2(5, 560 * 560 / height);
        for (int i = 0; i < order.Length; i++)
        {
            int id = order[i];
            rows[id].rectTransform.anchoredPosition = new Vector2(
                id == current ? -17 : 15, -58 - i * Pitch - (i > selected ? gap : 0));
        }
        scroll.StopMovement();
        float offset = Mathf.Clamp(scroll.content.anchoredPosition.y, top + Pitch + gap + 5 - 560, top);
        scroll.content.anchoredPosition = Vector2.up * Mathf.Clamp(offset, 0, height - 560);
    }
}
