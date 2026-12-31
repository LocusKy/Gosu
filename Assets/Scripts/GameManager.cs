using UnityEngine;
using TMPro;
using UnityEngine.UI;
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI comboText;
    public JudgmentUI judgmentPrefab;
public Transform judgmentContainer;
   public TextMeshProUGUI accuracyText;

    public int score = 0;
    public int combo = 0;
    public int maxCombo = 0;
    [Header("Health System")]
public float maxHP = 100f;
public float currentHP = 100f;
public Image hpFill;
    public int perfectHits = 0;
public int greatHits = 0;
public int goodHits = 0;
public int okHits = 0;
public int misses = 0;

    void Awake()
    {
        Instance = this;
    }

    public void RegisterHit(int points)
    {
        score += points;
        combo++;
        if (points == 300)
    ChangeHP(3f);
else if (points == 200)
    ChangeHP(2f);
else if (points == 100)
    ChangeHP(1f);

        if (combo > maxCombo)
        {
            maxCombo = combo;
        }

       if (points == 300)
    perfectHits++;
else if (points == 200)
    greatHits++;
else if (points == 100)
    goodHits++;
else if (points == 50)
    okHits++;
        UpdateScoreUI();
        UpdateComboUI();
        UpdateAccuracyUI();
    }

   public void RegisterMiss(bool hitFake = false)
{
    misses++;
    combo = 0;

    ChangeHP(hitFake ? -15f : -10f);

    UpdateComboUI();
    UpdateAccuracyUI();

}    void UpdateScoreUI()
{
    scoreText.text = score.ToString("D8");
}

void UpdateComboUI()
{
    comboText.text = combo + "x";
}


public float CalculateAccuracy()
{
    int totalNotes = perfectHits + greatHits + goodHits + okHits + misses;

    if (totalNotes == 0)
        return 100f;

    int earnedPoints =
        perfectHits * 300 +
        greatHits * 200 +
        goodHits * 100 +
        okHits * 50;

    int maximumPoints = totalNotes * 300;

    return (float)earnedPoints / maximumPoints * 100f;
}

void UpdateAccuracyUI()
{
    accuracyText.text = CalculateAccuracy().ToString("F2") + "%";
}

public void ShowJudgment(string judgment, Vector3 worldPosition)
{
    JudgmentUI newJudgment = Instantiate(
        judgmentPrefab,
        judgmentContainer
    );

    newJudgment.ShowJudgment(judgment, worldPosition);
}


public void ChangeHP(float amount)
{
    currentHP = Mathf.Clamp(
        currentHP + amount,
        0f,
        maxHP
    );


}
private float displayedHP = 1f;
private float hpVelocity;

void LateUpdate()
{
    if (hpFill == null || maxHP <= 0f)
        return;

    // Ease the displayed bar toward the player's actual HP.
    float target = Mathf.Clamp01(currentHP / maxHP);

    displayedHP = Mathf.SmoothDamp(
        displayedHP, target, ref hpVelocity, 0.10f
    );

    // Finish the animation cleanly, especially at zero HP.
    if (Mathf.Abs(displayedHP - target) < 0.001f)
    {
        displayedHP = target;
        hpVelocity = 0f;
    }

    // Keep the left edge fixed and preserve the 3-unit border.
    RectTransform fill = hpFill.rectTransform;
    RectTransform background = (RectTransform)fill.parent;
    float fullWidth = Mathf.Max(0f, background.rect.width - 6f);

    Vector2 edge = fill.offsetMax;
    edge.x = -3f - fullWidth * (1f - displayedHP);
    fill.offsetMax = edge;

    hpFill.enabled = displayedHP > 0f;

    // Fade from mint at 50% HP to pink at 25% HP.
    Color mint = new Color32(82, 214, 164, 255);
    Color pink = new Color32(255, 99, 139, 255);

    float blend = Mathf.InverseLerp(0.25f, 0.5f, displayedHP);
    hpFill.color = Color.Lerp(pink, mint, blend);
}
}
