using UnityEngine;
using TMPro;
using UnityEngine.UI;
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    SongManager song;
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

    // HP per ordinary miss, 300 judgment and completed orbit, fixed for the run.
    (float miss, float perfect, int orbit) health;
    internal int OrbitReward => health.orbit;

    void Awake()
    {
        Instance = this;
        health = SongCatalog.Level switch
        {
            Difficulty.Hard => (12f, 2.5f, 7),
            Difficulty.Insane => (15f, 2f, 5),
            Difficulty.Expert => (18f, 1.5f, 4),
            _ => (10f, 3f, 8)
        };
    }

    public void RegisterHit(int points)
    {
        score += points;
        combo++;
        if (points == 300 || points == 200 || points == 100)
            ChangeHP(health.perfect * points / 300f);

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

    ChangeHP(-health.miss * (hitFake ? 1.5f : 1f));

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
    if (currentHP <= 0 && PlayMods.Has(PlayMod.NoFail)) currentHP = 1;
    if (currentHP <= 0 && song) song.Fail();


}

    void Start()
    {
        song = FindAnyObjectByType<SongManager>();
        gameObject.AddComponent<GameplayHud>().Build(this, song);
    }
}
