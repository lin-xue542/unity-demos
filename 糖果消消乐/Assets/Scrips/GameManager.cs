using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    //甜品的种类
    public enum SweetsType
    {
        EMPTY,
        NORMAL,
        BARRIER,
        ROW_CLEAR,
        COLUMN_CLEAR,
        RAINBOWCANDY,
        COUNT//标记类型
    }

    //甜品预制体的字典，通过种类得到对应游戏物体
    public Dictionary<SweetsType, GameObject> sweetPrefabDict;

    //字典的初始化不能使用拖拽，选择用结构体对其进行初始化
    [System.Serializable]
    public struct SweetPrefab
    {
        public SweetsType type;
        public GameObject perfab;
    }
    public SweetPrefab[] sweetPrefabs;

    //单例
    private static GameManager _instance;
    public static GameManager Instance { get => _instance; set => _instance = value; }

    [Header("棋盘设置")]
    public int xColumn = 9;//列
    public int yRow = 8;//行
    public float fillTime = 0.1f;//填充间隔
    [Tooltip("初始饼干位置（建议放在最底行，避免挡住上方糖果下落）")]
    public Vector2Int[] barrierPositions;

    [Header("关卡设置")]
    public float gameTime = 60f;//倒计时
    public int targetScore = 1500;//过关目标分数
    public int scorePerSweet = 10;
    public int scorePerBarrier = 20;
    public int scorePerSpecialBonus = 20;
    public int scorePerSpecialCreate = 50;

    [Header("UI引用")]
    public Text timeText;
    public Text playerScoreText;
    public Text finalScoreText;
    public Text gameOverTitleText;
    public Text targetScoreText;
    public Text finalStarText;
    public Text replayButtonText;
    public Text toastText;
    public GameObject gameOverpanel;
    public GameObject gridPrefab;//棋盘底板

    [Header("提示与洗牌")]
    public float hintDelay = 8f;

    [Header("音效与特效")]
    public AudioClip swapAudio;
    public AudioClip specialCreateAudio;
    public AudioClip winAudio;
    public AudioSource bgmSource;
    public Sprite beamEffectSprite;
    public Sprite glowEffectSprite;
    public Sprite ringEffectSprite;

    private float addScoreTime;//计分动画的刷新间隔
    private int currentScore;//当前显示的分数
    public int playerScore = 0;

    [SerializeField] private float remainTime;
    private bool gameOver;
    private bool gameStarted;
    private bool isBusy;

    //棋盘数据
    private GameSweet[,] sweets;
    private GameSweet pressedSweet;
    private GameSweet enteredSweet;

    //彩虹糖被交换时指定的目标颜色
    private bool rainbowHasTarget;
    private ColorSweet.ColorType rainbowTargetColor;
    //本次交换后可以优先放置特殊糖的位置
    private Vector2Int[] bonusPositions;
    //达到目标分后，等待棋盘结算完成再弹出胜利面板
    private bool pendingWin;

    //关卡、提示与洗牌状态
    private int currentLevelIndex;
    private bool lastGameWon;
    private float idleTime;
    private Coroutine hintRoutine;
    private GameObject hintObjA;
    private GameObject hintObjB;
    private Coroutine toastRoutine;

    private struct PendingSpecial
    {
        public int x;
        public int y;
        public SweetsType type;
        public ColorSweet.ColorType color;
    }

    public int Columns { get { return xColumn; } }
    public int Rows { get { return yRow; } }
    public bool IsBusy { get { return isBusy; } }
    public bool IsGameOver { get { return gameOver; } }
    public bool IsGameStarted { get { return gameStarted; } }
    public float RemainTime { get { return remainTime; } }
    public int CurrentLevelIndex { get { return currentLevelIndex; } }
    public bool LastGameWon { get { return lastGameWon; } }

    public GameSweet GetSweet(int x, int y)
    {
        if (sweets == null || x < 0 || x >= xColumn || y < 0 || y >= yRow) return null;
        return sweets[x, y];
    }

    private void Awake()//单例要在所有物体之前创建出来，所以需要在awake初始化
    {
        _instance = this;
        remainTime = gameTime;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    void Start()
    {
        //读取当前关卡的配置
        currentLevelIndex = GameProgress.SelectedLevelIndex;
        LevelConfig levelCfg = GameProgress.GetLevel(currentLevelIndex);
        if (levelCfg != null)
        {
            gameTime = levelCfg.timeLimit;
            targetScore = levelCfg.targetScore;
            barrierPositions = levelCfg.barriers;
        }

        //字典实例化
        sweetPrefabDict = new Dictionary<SweetsType, GameObject>();
        for (int i = 0; i < sweetPrefabs.Length; i++)
        {
            if (sweetPrefabs[i].perfab != null && !sweetPrefabDict.ContainsKey(sweetPrefabs[i].type))
            {
                sweetPrefabDict.Add(sweetPrefabs[i].type, sweetPrefabs[i].perfab);
            }
        }

        //地图底板
        for (int x = 0; x < xColumn; x++)
        {
            for (int y = 0; y < yRow; y++)
            {
                GameObject chocolate = Instantiate(gridPrefab, CorrectPosition(x, y), Quaternion.identity);
                chocolate.transform.SetParent(transform);
            }
        }

        //糖果数组实例化：先创建空白甜品
        sweets = new GameSweet[xColumn, yRow];
        for (int x = 0; x < xColumn; x++)
        {
            for (int y = 0; y < yRow; y++)
            {
                CreateNewSweet(x, y, SweetsType.EMPTY);
            }
        }

        //创建初始饼干（关卡配置为空数组时表示本关没有饼干）
        if (barrierPositions != null)
        {
            for (int i = 0; i < barrierPositions.Length; i++)
            {
                int bx = barrierPositions[i].x;
                int by = barrierPositions[i].y;
                if (bx < 0 || bx >= xColumn || by < 0 || by >= yRow) continue;
                if (sweets[bx, by] != null) Destroy(sweets[bx, by].gameObject);
                CreateNewSweet(bx, by, SweetsType.BARRIER);
            }
        }

        //UI初始状态
        if (gameOverpanel != null) gameOverpanel.SetActive(false);
        if (playerScoreText != null) playerScoreText.text = "0";
        if (targetScoreText != null) targetScoreText.text = "第" + (currentLevelIndex + 1) + "关 · 目标 " + targetScore;
        if (finalStarText != null) finalStarText.text = "";
        if (replayButtonText != null) replayButtonText.text = "重玩";
        if (toastText != null)
        {
            Color tc = toastText.color;
            tc.a = 0f;
            toastText.color = tc;
        }
        if (bgmSource != null)
        {
            bgmSource.mute = !GameSettings.MusicEnabled;
        }
        currentScore = 0;
        playerScore = 0;
        lastGameWon = false;
        idleTime = 0f;
        UpdateTimeText();

        //初始填充
        gameStarted = false;
        gameOver = false;
        isBusy = true;
        remainTime = gameTime;
        StartCoroutine(AllFill(true));
    }

    private void Update()
    {
        if (!gameStarted || gameOver)
        {
            UpdateScoreAnimation();
            return;
        }

        remainTime -= Time.deltaTime;
        if (remainTime <= 0f)
        {
            remainTime = 0f;
            UpdateTimeText();
            TriggerGameOver(playerScore >= targetScore);
            return;
        }

        UpdateTimeText();
        UpdateScoreAnimation();
        UpdateIdleHint();
    }

    private void UpdateTimeText()
    {
        if (timeText != null)
        {
            timeText.text = Mathf.Max(0, Mathf.CeilToInt(remainTime)).ToString();
        }
    }

    private void UpdateScoreAnimation()
    {
        if (playerScoreText == null) return;
        if (currentScore == playerScore) return;

        if (currentScore > playerScore) currentScore = playerScore;

        addScoreTime += Time.deltaTime;
        if (addScoreTime >= 0.05f)
        {
            addScoreTime = 0f;
            int diff = playerScore - currentScore;
            int step = Mathf.Max(1, Mathf.CeilToInt(diff * 0.25f));
            currentScore = Mathf.Min(playerScore, currentScore + step);
            playerScoreText.text = currentScore.ToString();
        }
    }

    public Vector3 CorrectPosition(int x, int y)
    {
        return new Vector3(transform.position.x - xColumn / 2f + x, transform.position.y + yRow / 2f - y);
    }

    //产生甜品的方法
    public GameSweet CreateNewSweet(int x, int y, SweetsType type)
    {
        GameObject prefab;
        if (!sweetPrefabDict.TryGetValue(type, out prefab) || prefab == null) return null;

        GameObject newSweet = Instantiate(prefab, CorrectPosition(x, y), Quaternion.identity);
        newSweet.transform.parent = transform;
        sweets[x, y] = newSweet.GetComponent<GameSweet>();
        sweets[x, y].Init(x, y, this, type);
        return sweets[x, y];
    }

    //填充方法
    public IEnumerator AllFill(bool isInitial = false)
    {
        bool needRefill = true;
        while (needRefill)
        {
            yield return new WaitForSeconds(fillTime);
            while (Fill())
            {
                yield return new WaitForSeconds(fillTime);//每次填充后等待fillTime的时间
            }
            //清除所有已经匹配好的甜品（同时处理特殊糖生成与连锁）
            needRefill = ClearAllMatchedSweet();
        }

        if (isInitial)
        {
            gameStarted = true;
            isBusy = false;
            AfterBoardSettled(true);
        }
        else
        {
            isBusy = false;
            if (pendingWin && !gameOver)
            {
                pendingWin = false;
                TriggerGameOver(true);
            }
            else
            {
                AfterBoardSettled(false);
            }
        }
    }

    public bool Fill()
    {
        bool filledNotFinished = false;
        for (int y = yRow - 2; y >= 0; y--)
        {
            for (int x = 0; x < xColumn; x++)
            {
                GameSweet sweet = sweets[x, y];
                if (sweet == null || !sweet.CanMove()) continue;

                GameSweet sweetBelow = sweets[x, y + 1];
                if (sweetBelow.Type == SweetsType.EMPTY)//垂直填充
                {
                    Destroy(sweetBelow.gameObject);
                    sweet.MovedComponent1.Move(x, y + 1, fillTime);
                    sweets[x, y + 1] = sweet;
                    CreateNewSweet(x, y, SweetsType.EMPTY);
                    filledNotFinished = true;
                }
                else
                {
                    //斜向填充：仅当目标列上方被不可移动障碍挡住、糖果无法从正上方落下时才绕行
                    for (int down = -1; down <= 1; down += 2)
                    {
                        int downX = x + down;
                        if (downX < 0 || downX >= xColumn) continue;

                        GameSweet downSweet = sweets[downX, y + 1];
                        if (downSweet == null || downSweet.Type != SweetsType.EMPTY) continue;

                        bool blockedByObstacle = false;
                        bool hasMovableAbove = false;
                        for (int aboveY = y; aboveY >= 0; aboveY--)
                        {
                            GameSweet sweetAbove = sweets[downX, aboveY];
                            if (sweetAbove == null) continue;
                            if (sweetAbove.CanMove())
                            {
                                hasMovableAbove = true;
                                break;
                            }
                            if (sweetAbove.Type != SweetsType.EMPTY)
                            {
                                blockedByObstacle = true;
                                break;
                            }
                        }

                        if (blockedByObstacle && !hasMovableAbove)
                        {
                            Destroy(downSweet.gameObject);
                            sweet.MovedComponent1.Move(downX, y + 1, fillTime);
                            sweets[downX, y + 1] = sweet;
                            CreateNewSweet(x, y, SweetsType.EMPTY);
                            filledNotFinished = true;
                            break;
                        }
                    }
                }
            }
        }

        //处理最上面的一排
        for (int x = 0; x < xColumn; x++)
        {
            GameSweet sweet = sweets[x, 0];
            if (sweet != null && sweet.Type == SweetsType.EMPTY)
            {
                Destroy(sweet.gameObject);
                GameObject newSweet = Instantiate(sweetPrefabDict[SweetsType.NORMAL], CorrectPosition(x, -1), Quaternion.identity);
                newSweet.transform.SetParent(transform);
                sweets[x, 0] = newSweet.GetComponent<GameSweet>();
                sweets[x, 0].Init(x, -1, this, SweetsType.NORMAL);
                sweets[x, 0].MovedComponent1.Move(x, 0, fillTime);
                sweets[x, 0].ColorComponent1.SetColor((ColorSweet.ColorType)Random.Range(0, sweets[x, 0].ColorComponent1.NUMColors));
                filledNotFinished = true;
            }
        }
        return filledNotFinished;
    }

    //甜品是否相邻
    private bool IsFriend(GameSweet sweet1, GameSweet sweet2)
    {
        if (sweet1 == null || sweet2 == null || sweet1 == sweet2) return false;
        return Mathf.Abs(sweet1.X - sweet2.X) + Mathf.Abs(sweet1.Y - sweet2.Y) == 1;
    }

    //交换两个甜品
    private void ExchangeSweets(GameSweet sweet1, GameSweet sweet2)
    {
        if (gameOver || isBusy || !gameStarted) return;
        if (sweet1 == null || sweet2 == null) return;
        if (!sweet1.CanMove() || !sweet2.CanMove()) return;

        isBusy = true;
        StartCoroutine(ExchangeRoutine(sweet1, sweet2));
    }

    private IEnumerator ExchangeRoutine(GameSweet sweet1, GameSweet sweet2)
    {
        int x1 = sweet1.X, y1 = sweet1.Y;
        int x2 = sweet2.X, y2 = sweet2.Y;

        bool s1Rainbow = IsRainbow(sweet1);
        bool s2Rainbow = IsRainbow(sweet2);
        bool s1Striped = IsStriped(sweet1);
        bool s2Striped = IsStriped(sweet2);

        //交换网格数据与位置
        sweets[x1, y1] = sweet2;
        sweets[x2, y2] = sweet1;
        sweet1.MovedComponent1.Move(x2, y2, fillTime);
        sweet2.MovedComponent1.Move(x1, y1, fillTime);
        PlaySound(swapAudio, CorrectPosition(x1, y1), 0.45f);
        yield return new WaitForSeconds(fillTime);

        bool valid = false;

        if (s1Rainbow || s2Rainbow)
        {
            //彩虹糖与任意糖果交换：清除同色糖果；两颗彩虹糖交换则清空全盘
            valid = true;
            if (s1Rainbow && s2Rainbow)
            {
                rainbowHasTarget = false;
                ShowToast("全屏清除！");
                ClearWholeBoard();
            }
            else
            {
                GameSweet rainbow = s1Rainbow ? sweet1 : sweet2;
                GameSweet other = s1Rainbow ? sweet2 : sweet1;
                if (other != null && other.ColorComponent1 != null)
                {
                    ColorSweet.ColorType targetColor = other.ColorComponent1.Color;
                    if (IsStriped(other))
                    {
                        //彩虹糖+条纹糖：把该颜色普通糖果全部变成同方向条纹糖，再一起引爆
                        ConvertColorToStripe(targetColor, other.Type);
                        ShowToast("彩虹风暴！");
                    }
                    else
                    {
                        ShowToast("同色清除！");
                    }
                    rainbowHasTarget = true;
                    rainbowTargetColor = targetColor;
                }
                else
                {
                    rainbowHasTarget = false;
                }
                ClearSweet(rainbow.X, rainbow.Y);
            }
            SpawnRingEffect(Vector3.zero, new Color(1f, 0.95f, 0.7f), 0.6f, 1.4f);
        }
        else if (s1Striped && s2Striped)
        {
            //两条纹糖交换：直接同时引爆
            valid = true;
            ShowToast("条纹风暴！");
            ClearSweet(sweet1.X, sweet1.Y);
            ClearSweet(sweet2.X, sweet2.Y);
        }
        else if (HasAnyMatch(sweet1) || HasAnyMatch(sweet2))
        {
            valid = true;
            bonusPositions = new Vector2Int[] { new Vector2Int(sweet1.X, sweet1.Y), new Vector2Int(sweet2.X, sweet2.Y) };
        }

        if (!valid)
        {
            //没有产生匹配：换回原位
            sweets[x1, y1] = sweet1;
            sweets[x2, y2] = sweet2;
            sweet1.MovedComponent1.Move(x1, y1, fillTime);
            sweet2.MovedComponent1.Move(x2, y2, fillTime);
            yield return new WaitForSeconds(fillTime);
            isBusy = false;
            yield break;
        }

        yield return StartCoroutine(AllFill(false));
    }

    //鼠标操作甜品的代码
    #region 输入
    public void PressSweet(GameSweet sweet)
    {
        if (gameOver || isBusy || !gameStarted)
        {
            pressedSweet = null;
            return;
        }
        ResetIdleHint();
        pressedSweet = sweet;
    }

    public void EnterSweet(GameSweet sweet)
    {
        if (gameOver || isBusy || !gameStarted)
        {
            enteredSweet = null;
            return;
        }
        ResetIdleHint();
        enteredSweet = sweet;
    }

    public void ReleaseSweet()
    {
        if (gameOver || isBusy || !gameStarted)
        {
            pressedSweet = null;
            enteredSweet = null;
            return;
        }

        ResetIdleHint();
        GameSweet from = pressedSweet;
        GameSweet to = enteredSweet;
        pressedSweet = null;
        enteredSweet = null;

        if (from != null && to != null && IsFriend(from, to))
        {
            ExchangeSweets(from, to);
        }
    }
    #endregion

    //匹配与清除
    #region 匹配与清除
    private bool IsRainbow(GameSweet sweet)
    {
        return sweet != null && sweet.Type == SweetsType.RAINBOWCANDY;
    }

    private bool IsStriped(GameSweet sweet)
    {
        return sweet != null && (sweet.Type == SweetsType.ROW_CLEAR || sweet.Type == SweetsType.COLUMN_CLEAR);
    }

    private bool MatchesColor(int x, int y, ColorSweet.ColorType color)
    {
        if (x < 0 || x >= xColumn || y < 0 || y >= yRow) return false;
        GameSweet s = sweets[x, y];
        if (s == null || !s.CanColor() || s.ColorComponent1 == null) return false;
        if (s.Type == SweetsType.EMPTY || s.Type == SweetsType.BARRIER) return false;
        return s.ColorComponent1.Color == color;
    }

    private List<Vector2Int> CollectHorizontal(int x, int y, ColorSweet.ColorType color)
    {
        List<Vector2Int> run = new List<Vector2Int>();
        for (int cx = x; cx >= 0; cx--)
        {
            if (!MatchesColor(cx, y, color)) break;
            run.Add(new Vector2Int(cx, y));
        }
        for (int cx = x + 1; cx < xColumn; cx++)
        {
            if (!MatchesColor(cx, y, color)) break;
            run.Add(new Vector2Int(cx, y));
        }
        return run;
    }

    private List<Vector2Int> CollectVertical(int x, int y, ColorSweet.ColorType color)
    {
        List<Vector2Int> run = new List<Vector2Int>();
        for (int cy = y; cy >= 0; cy--)
        {
            if (!MatchesColor(x, cy, color)) break;
            run.Add(new Vector2Int(x, cy));
        }
        for (int cy = y + 1; cy < yRow; cy++)
        {
            if (!MatchesColor(x, cy, color)) break;
            run.Add(new Vector2Int(x, cy));
        }
        return run;
    }

    private bool HasAnyMatch(GameSweet sweet)
    {
        if (sweet == null || !sweet.CanColor() || sweet.ColorComponent1 == null) return false;
        if (sweet.Type == SweetsType.EMPTY || sweet.Type == SweetsType.BARRIER) return false;
        ColorSweet.ColorType color = sweet.ColorComponent1.Color;
        return CollectHorizontal(sweet.X, sweet.Y, color).Count >= 3 ||
               CollectVertical(sweet.X, sweet.Y, color).Count >= 3;
    }

    private bool ContainsPosition(List<Vector2Int> list, Vector2Int p)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == p) return true;
        }
        return false;
    }

    private void AddUniquePosition(List<Vector2Int> list, Vector2Int p)
    {
        if (!ContainsPosition(list, p)) list.Add(p);
    }

    private bool IsAnchorCandidate(Vector2Int p, HashSet<int> used)
    {
        if (p.x < 0 || p.x >= xColumn || p.y < 0 || p.y >= yRow) return false;
        if (used != null && used.Contains(p.y * xColumn + p.x)) return false;
        GameSweet s = sweets[p.x, p.y];
        return s != null && s.Type == SweetsType.NORMAL;
    }

    private struct MatchRun
    {
        public bool horizontal;
        public ColorSweet.ColorType color;
        public List<Vector2Int> cells;
    }

    private bool IsColoredMatchable(GameSweet sweet)
    {
        return sweet != null && sweet.CanColor() && sweet.ColorComponent1 != null
            && sweet.Type != SweetsType.EMPTY && sweet.Type != SweetsType.BARRIER
            && sweet.Type != SweetsType.RAINBOWCANDY;
    }

    private void CollectAllRuns(List<MatchRun> runs)
    {
        //横向连续段
        for (int y = 0; y < yRow; y++)
        {
            int x = 0;
            while (x < xColumn)
            {
                GameSweet sweet = sweets[x, y];
                if (!IsColoredMatchable(sweet)) { x++; continue; }
                ColorSweet.ColorType color = sweet.ColorComponent1.Color;
                List<Vector2Int> cells = new List<Vector2Int>();
                while (x < xColumn && MatchesColor(x, y, color))
                {
                    cells.Add(new Vector2Int(x, y));
                    x++;
                }
                if (cells.Count >= 3)
                {
                    MatchRun run = new MatchRun();
                    run.horizontal = true;
                    run.color = color;
                    run.cells = cells;
                    runs.Add(run);
                }
            }
        }
        //纵向连续段
        for (int x = 0; x < xColumn; x++)
        {
            int y = 0;
            while (y < yRow)
            {
                GameSweet sweet = sweets[x, y];
                if (!IsColoredMatchable(sweet)) { y++; continue; }
                ColorSweet.ColorType color = sweet.ColorComponent1.Color;
                List<Vector2Int> cells = new List<Vector2Int>();
                while (y < yRow && MatchesColor(x, y, color))
                {
                    cells.Add(new Vector2Int(x, y));
                    y++;
                }
                if (cells.Count >= 3)
                {
                    MatchRun run = new MatchRun();
                    run.horizontal = false;
                    run.color = color;
                    run.cells = cells;
                    runs.Add(run);
                }
            }
        }
    }

    private bool RunsShareCell(MatchRun a, MatchRun b)
    {
        for (int i = 0; i < a.cells.Count; i++)
        {
            for (int j = 0; j < b.cells.Count; j++)
            {
                if (a.cells[i] == b.cells[j]) return true;
            }
        }
        return false;
    }

    private bool RunTouchesGroup(MatchRun run, List<int> group, List<MatchRun> runs)
    {
        for (int i = 0; i < group.Count; i++)
        {
            if (RunsShareCell(run, runs[group[i]])) return true;
        }
        return false;
    }

    private Vector2Int PickAnchorForGroup(List<MatchRun> runs, List<int> group, List<Vector2Int> unionCells, HashSet<int> hCells, HashSet<int> vCells, Vector2Int[] bonuses, HashSet<int> used)
    {
        //1.优先放在交换过的糖果位置
        if (bonuses != null)
        {
            for (int i = 0; i < bonuses.Length; i++)
            {
                Vector2Int b = bonuses[i];
                bool inGroup = false;
                for (int k = 0; k < unionCells.Count; k++)
                {
                    if (unionCells[k] == b) { inGroup = true; break; }
                }
                if (inGroup && IsAnchorCandidate(b, used)) return b;
            }
        }

        //2.放在横竖交叉点（L/T形）
        foreach (int key in hCells)
        {
            if (vCells.Contains(key))
            {
                Vector2Int p = new Vector2Int(key % xColumn, key / xColumn);
                if (IsAnchorCandidate(p, used)) return p;
            }
        }

        //3.放在最长一条的中间位置
        MatchRun longest = runs[group[0]];
        for (int i = 1; i < group.Count; i++)
        {
            MatchRun candidateRun = runs[group[i]];
            if (candidateRun.cells.Count > longest.cells.Count) longest = candidateRun;
        }
        Vector2Int middle = longest.cells[longest.cells.Count / 2];
        if (IsAnchorCandidate(middle, used)) return middle;
        for (int i = 0; i < longest.cells.Count; i++)
        {
            if (IsAnchorCandidate(longest.cells[i], used)) return longest.cells[i];
        }
        for (int i = 0; i < unionCells.Count; i++)
        {
            if (IsAnchorCandidate(unionCells[i], used)) return unionCells[i];
        }
        return new Vector2Int(-1, -1);
    }

    private void CreateSpecialSweet(int x, int y, SweetsType type, ColorSweet.ColorType color)
    {
        GameSweet old = sweets[x, y];
        if (old != null) Destroy(old.gameObject);

        GameSweet created = CreateNewSweet(x, y, type);
        if (created != null && created.ColorComponent1 != null)
        {
            created.ColorComponent1.SetColor(color);
        }

        if (gameStarted)
        {
            AddScore(scorePerSpecialCreate);
            PlaySound(specialCreateAudio, CorrectPosition(x, y), 0.6f);
            SpawnBurstEffect(CorrectPosition(x, y), GetEffectColor(color), 0.12f, 0.32f);
        }
    }

    //扫描全盘并消除所有匹配，同时按规则生成特殊糖
    private bool ClearAllMatchedSweet()
    {
        Vector2Int[] bonuses = bonusPositions;
        bonusPositions = null;

        bool needRefill = false;
        List<Vector2Int> toClear = new List<Vector2Int>();
        List<PendingSpecial> specials = new List<PendingSpecial>();
        HashSet<int> specialCells = new HashSet<int>();

        List<MatchRun> runs = new List<MatchRun>();
        CollectAllRuns(runs);
        if (runs.Count == 0) return false;

        bool[] usedRun = new bool[runs.Count];
        for (int i = 0; i < runs.Count; i++)
        {
            if (usedRun[i]) continue;

            //把同色且相交的连续段合并成一组（处理L/T形）
            List<int> group = new List<int>();
            group.Add(i);
            usedRun[i] = true;
            ColorSweet.ColorType groupColor = runs[i].color;

            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int j = 0; j < runs.Count; j++)
                {
                    if (usedRun[j] || runs[j].color != groupColor) continue;
                    if (RunTouchesGroup(runs[j], group, runs))
                    {
                        usedRun[j] = true;
                        group.Add(j);
                        merged = true;
                    }
                }
            }

            List<Vector2Int> unionCells = new List<Vector2Int>();
            HashSet<int> hCells = new HashSet<int>();
            HashSet<int> vCells = new HashSet<int>();
            int maxH = 0, maxV = 0;
            for (int g = 0; g < group.Count; g++)
            {
                MatchRun run = runs[group[g]];
                if (run.horizontal) maxH = Mathf.Max(maxH, run.cells.Count);
                else maxV = Mathf.Max(maxV, run.cells.Count);

                for (int c = 0; c < run.cells.Count; c++)
                {
                    Vector2Int p = run.cells[c];
                    AddUniquePosition(unionCells, p);
                    int key = p.y * xColumn + p.x;
                    if (run.horizontal) hCells.Add(key);
                    else vCells.Add(key);
                }
            }

            bool isCross = false;
            foreach (int key in hCells)
            {
                if (vCells.Contains(key)) { isCross = true; break; }
            }

            SweetsType specialType = SweetsType.EMPTY;
            if (isCross || maxH >= 5 || maxV >= 5)
            {
                specialType = SweetsType.RAINBOWCANDY;
            }
            else if (maxH == 4)
            {
                specialType = SweetsType.ROW_CLEAR;
            }
            else if (maxV == 4)
            {
                specialType = SweetsType.COLUMN_CLEAR;
            }

            Vector2Int anchor = new Vector2Int(-1, -1);
            bool hasAnchor = false;
            if (specialType != SweetsType.EMPTY)
            {
                anchor = PickAnchorForGroup(runs, group, unionCells, hCells, vCells, bonuses, specialCells);
                if (anchor.x >= 0 && anchor.y >= 0)
                {
                    hasAnchor = true;
                    PendingSpecial ps = new PendingSpecial();
                    ps.x = anchor.x;
                    ps.y = anchor.y;
                    ps.type = specialType;
                    ps.color = groupColor;
                    specials.Add(ps);
                    specialCells.Add(anchor.y * xColumn + anchor.x);
                }
            }

            for (int c = 0; c < unionCells.Count; c++)
            {
                Vector2Int p = unionCells[c];
                if (hasAnchor && p.x == anchor.x && p.y == anchor.y) continue;
                AddUniquePosition(toClear, p);
            }
        }

        for (int i = 0; i < toClear.Count; i++)
        {
            if (ClearSweet(toClear[i].x, toClear[i].y)) needRefill = true;
        }

        for (int i = 0; i < specials.Count; i++)
        {
            PendingSpecial ps = specials[i];
            CreateSpecialSweet(ps.x, ps.y, ps.type, ps.color);
            needRefill = true;
        }

        return needRefill;
    }

    //清除单个甜品，并触发特殊效果与相邻饼干破碎
    public bool ClearSweet(int x, int y)
    {
        if (sweets == null || x < 0 || x >= xColumn || y < 0 || y >= yRow) return false;
        GameSweet sweet = sweets[x, y];
        if (sweet == null || sweet.Type == SweetsType.EMPTY) return false;
        if (!sweet.CanClear() || sweet.ClearedComponent == null || sweet.ClearedComponent.IsClearing) return false;

        SweetsType type = sweet.Type;
        ColorSweet.ColorType color = sweet.ColorComponent1 != null ? sweet.ColorComponent1.Color : ColorSweet.ColorType.ANY;
        Vector3 worldPos = CorrectPosition(x, y);
        Color fxColor = GetEffectColor(color);

        sweet.ClearedComponent.Clear();
        AddScore(type == SweetsType.BARRIER ? scorePerBarrier : scorePerSweet);
        CreateNewSweet(x, y, SweetsType.EMPTY);

        switch (type)
        {
            case SweetsType.ROW_CLEAR:
                AddScore(scorePerSpecialBonus);
                SpawnBeamEffect(y, false, fxColor);
                PlaySound(specialCreateAudio, worldPos, 0.5f);
                for (int cx = 0; cx < xColumn; cx++)
                {
                    if (cx != x) ClearSweet(cx, y);
                }
                break;
            case SweetsType.COLUMN_CLEAR:
                AddScore(scorePerSpecialBonus);
                SpawnBeamEffect(x, true, fxColor);
                PlaySound(specialCreateAudio, worldPos, 0.5f);
                for (int cy = 0; cy < yRow; cy++)
                {
                    if (cy != y) ClearSweet(x, cy);
                }
                break;
            case SweetsType.RAINBOWCANDY:
                AddScore(scorePerSpecialBonus);
                ColorSweet.ColorType targetColor;
                bool hasTarget = rainbowHasTarget;
                targetColor = rainbowTargetColor;
                rainbowHasTarget = false;
                if (!hasTarget)
                {
                    targetColor = PickMostCommonColor();
                }
                if (targetColor != ColorSweet.ColorType.ANY)
                {
                    SpawnRingEffect(worldPos, GetEffectColor(targetColor), 0.25f, 1.1f);
                    PlaySound(specialCreateAudio, worldPos, 0.6f);
                    ClearAllOfColor(targetColor);
                }
                break;
        }

        if (type != SweetsType.BARRIER)
        {
            ClearAdjacentBarriers(x, y);
        }

        return true;
    }

    private void ClearAllOfColor(ColorSweet.ColorType color)
    {
        for (int x = 0; x < xColumn; x++)
        {
            for (int y = 0; y < yRow; y++)
            {
                GameSweet s = sweets[x, y];
                if (s != null && s.CanColor() && s.ColorComponent1 != null && s.ColorComponent1.Color == color)
                {
                    ClearSweet(x, y);
                }
            }
        }
    }

    private ColorSweet.ColorType PickMostCommonColor()
    {
        int[] counts = new int[(int)ColorSweet.ColorType.COUNT];
        for (int x = 0; x < xColumn; x++)
        {
            for (int y = 0; y < yRow; y++)
            {
                GameSweet s = sweets[x, y];
                if (s == null || !s.CanColor() || s.ColorComponent1 == null) continue;
                ColorSweet.ColorType c = s.ColorComponent1.Color;
                if (c == ColorSweet.ColorType.ANY || (int)c >= counts.Length) continue;
                counts[(int)c]++;
            }
        }
        int best = -1, bestCount = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] > bestCount)
            {
                bestCount = counts[i];
                best = i;
            }
        }
        return best >= 0 ? (ColorSweet.ColorType)best : ColorSweet.ColorType.ANY;
    }

    private void ClearWholeBoard()
    {
        for (int x = 0; x < xColumn; x++)
        {
            for (int y = 0; y < yRow; y++)
            {
                ClearSweet(x, y);
            }
        }
    }

    private void ClearAdjacentBarriers(int x, int y)
    {
        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dx[i];
            int ny = y + dy[i];
            if (nx < 0 || nx >= xColumn || ny < 0 || ny >= yRow) continue;
            GameSweet neighbor = sweets[nx, ny];
            if (neighbor != null && neighbor.Type == SweetsType.BARRIER)
            {
                ClearSweet(nx, ny);
            }
        }
    }
    #endregion

    //分数与结算
    #region 分数与结算
    private void AddScore(int amount)
    {
        if (!gameStarted || gameOver || amount <= 0) return;
        playerScore += amount;
        if (playerScore >= targetScore) pendingWin = true;
    }

    private void TriggerGameOver(bool win)
    {
        if (gameOver) return;
        gameOver = true;
        pendingWin = false;
        lastGameWon = win;
        ClearHint();
        if (toastRoutine != null)
        {
            StopCoroutine(toastRoutine);
            toastRoutine = null;
        }
        if (toastText != null)
        {
            Color tc = toastText.color;
            tc.a = 0f;
            toastText.color = tc;
        }

        if (bgmSource != null)
        {
            if (win) bgmSource.Pause();
            else bgmSource.volume = Mathf.Min(bgmSource.volume, 0.12f);
        }

        currentScore = playerScore;
        if (playerScoreText != null) playerScoreText.text = currentScore.ToString();
        if (finalScoreText != null) finalScoreText.text = playerScore.ToString();
        if (gameOverTitleText != null)
        {
            gameOverTitleText.text = win ? "恭喜过关！" : "时间到了！游戏结束！";
        }

        int stars = 0;
        if (win)
        {
            stars = GameProgress.CompleteLevel(currentLevelIndex, playerScore);
        }
        if (finalStarText != null)
        {
            finalStarText.text = new string('★', stars) + new string('☆', 3 - stars);
            finalStarText.color = win ? new Color(1f, 0.84f, 0.28f, 1f) : new Color(0.72f, 0.65f, 0.58f, 1f);
        }

        if (replayButtonText != null)
        {
            if (win)
            {
                bool hasNext = currentLevelIndex + 1 < GameProgress.LevelCount;
                replayButtonText.text = hasNext ? "下一关" : "再玩一次";
            }
            else
            {
                replayButtonText.text = "重玩";
            }
        }

        if (timeText != null && !win)
        {
            timeText.text = "0";
        }
        if (gameOverpanel != null) gameOverpanel.SetActive(true);

        if (win)
        {
            Vector3 soundPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            PlaySound(winAudio, soundPos, 1f);
            SpawnBurstEffect(Vector3.zero, new Color(1f, 0.9f, 0.4f), 0.5f, 1.6f);
        }
    }

    public void ReturnToMain()//返回主界面
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(0);
    }

    public void Replay()//重玩 / 胜利后进入下一关
    {
        if (lastGameWon && currentLevelIndex + 1 < GameProgress.LevelCount)
        {
            GameProgress.SelectedLevelIndex = currentLevelIndex + 1;
        }
        else
        {
            GameProgress.SelectedLevelIndex = currentLevelIndex;
        }
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(1);
    }
    #endregion

    //关卡辅助：有效步查找、提示、洗牌、提示消息
    #region 关卡辅助
    private bool IsColorSweet(GameSweet sweet, out ColorSweet.ColorType color)
    {
        color = ColorSweet.ColorType.ANY;
        if (sweet == null || !sweet.CanColor() || sweet.ColorComponent1 == null) return false;
        if (sweet.Type == SweetsType.EMPTY || sweet.Type == SweetsType.BARRIER || sweet.Type == SweetsType.RAINBOWCANDY) return false;
        color = sweet.ColorComponent1.Color;
        return true;
    }

    private bool HasRunInGrid(int[,] grid, int x, int y)
    {
        int c = grid[x, y];
        if (c < 0) return false;

        int count = 1;
        for (int i = x - 1; i >= 0 && grid[i, y] == c; i--) count++;
        for (int i = x + 1; i < xColumn && grid[i, y] == c; i++) count++;
        if (count >= 3) return true;

        count = 1;
        for (int i = y - 1; i >= 0 && grid[x, i] == c; i--) count++;
        for (int i = y + 1; i < yRow && grid[x, i] == c; i++) count++;
        return count >= 3;
    }

    public bool FindValidMove(out int x1, out int y1, out int x2, out int y2)
    {
        x1 = y1 = x2 = y2 = -1;
        if (sweets == null) return false;

        int[,] grid = new int[xColumn, yRow];
        for (int y = 0; y < yRow; y++)
        {
            for (int x = 0; x < xColumn; x++)
            {
                ColorSweet.ColorType c;
                grid[x, y] = IsColorSweet(sweets[x, y], out c) ? (int)c : -1;
            }
        }

        for (int y = 0; y < yRow; y++)
        {
            for (int x = 0; x < xColumn; x++)
            {
                for (int d = 0; d < 2; d++)
                {
                    int nx = x + (d == 0 ? 1 : 0);
                    int ny = y + (d == 1 ? 1 : 0);
                    if (nx >= xColumn || ny >= yRow) continue;
                    GameSweet a = sweets[x, y];
                    GameSweet b = sweets[nx, ny];
                    if (a == null || b == null || !a.CanMove() || !b.CanMove()) continue;

                    bool valid = false;
                    if (a.Type == SweetsType.RAINBOWCANDY || b.Type == SweetsType.RAINBOWCANDY) valid = true;
                    else if (IsStriped(a) && IsStriped(b)) valid = true;
                    else
                    {
                        int tmp = grid[x, y];
                        grid[x, y] = grid[nx, ny];
                        grid[nx, ny] = tmp;
                        valid = HasRunInGrid(grid, nx, ny) || HasRunInGrid(grid, x, y);
                        tmp = grid[x, y];
                        grid[x, y] = grid[nx, ny];
                        grid[nx, ny] = tmp;
                    }

                    if (valid)
                    {
                        x1 = x; y1 = y; x2 = nx; y2 = ny;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private void UpdateIdleHint()
    {
        if (isBusy || gameOver || !gameStarted) return;
        if (hintObjA != null) return;
        idleTime += Time.deltaTime;
        if (idleTime < hintDelay) return;

        int x1, y1, x2, y2;
        if (!FindValidMove(out x1, out y1, out x2, out y2)) return;
        ShowHint(x1, y1, x2, y2);
        idleTime = 0f;
    }

    private void ShowHint(int x1, int y1, int x2, int y2)
    {
        ClearHint();
        if (ringEffectSprite == null) return;
        hintObjA = CreateHintVisual(x1, y1);
        hintObjB = CreateHintVisual(x2, y2);
        hintRoutine = StartCoroutine(HintPulseRoutine());
    }

    private GameObject CreateHintVisual(int x, int y)
    {
        Vector3 pos = CorrectPosition(x, y);
        GameObject go = new GameObject("HintFX");
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ringEffectSprite;
        sr.sortingOrder = 17;
        sr.color = new Color(1f, 0.95f, 0.65f, 0.45f);
        go.transform.localScale = Vector3.one * 0.34f;
        return go;
    }

    private IEnumerator HintPulseRoutine()
    {
        float t = 0f;
        while (hintObjA != null || hintObjB != null)
        {
            t += Time.deltaTime;
            float k = 0.5f + 0.5f * Mathf.Sin(t * 6f);
            ApplyHintVisual(hintObjA, Mathf.Lerp(0.30f, 0.42f, k), Mathf.Lerp(0.35f, 0.85f, k));
            ApplyHintVisual(hintObjB, Mathf.Lerp(0.30f, 0.42f, k), Mathf.Lerp(0.35f, 0.85f, k));
            yield return null;
        }
        hintRoutine = null;
    }

    private void ApplyHintVisual(GameObject go, float scale, float alpha)
    {
        if (go == null) return;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }
    }

    private void ClearHint()
    {
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            hintRoutine = null;
        }
        if (hintObjA != null)
        {
            Destroy(hintObjA);
            hintObjA = null;
        }
        if (hintObjB != null)
        {
            Destroy(hintObjB);
            hintObjB = null;
        }
    }

    private void ResetIdleHint()
    {
        idleTime = 0f;
        ClearHint();
    }

    private void AfterBoardSettled(bool isInitial)
    {
        if (gameOver) return;

        int x1, y1, x2, y2;
        if (!FindValidMove(out x1, out y1, out x2, out y2))
        {
            ShuffleBoard();
            ShowToast("没有可用步数，重新洗牌！", 1.4f);
        }

        if (isInitial)
        {
            ShowToast("第 " + (currentLevelIndex + 1) + " 关 · 目标 " + targetScore + " 分", 1.5f);
        }
        idleTime = 0f;
        ClearHint();
    }

    private bool CreatesImmediateRun(int[,] grid, int x, int y, int color)
    {
        if (x >= 2 && grid[x - 1, y] == color && grid[x - 2, y] == color) return true;
        if (y >= 2 && grid[x, y - 1] == color && grid[x, y - 2] == color) return true;
        return false;
    }

    private bool HasValidMoveOnGrid(int[,] grid)
    {
        for (int y = 0; y < yRow; y++)
        {
            for (int x = 0; x < xColumn; x++)
            {
                for (int d = 0; d < 2; d++)
                {
                    int nx = x + (d == 0 ? 1 : 0);
                    int ny = y + (d == 1 ? 1 : 0);
                    if (nx >= xColumn || ny >= yRow) continue;
                    GameSweet a = sweets[x, y];
                    GameSweet b = sweets[nx, ny];
                    if (a == null || b == null || !a.CanMove() || !b.CanMove()) continue;
                    if (a.Type == SweetsType.RAINBOWCANDY || b.Type == SweetsType.RAINBOWCANDY) return true;
                    if (IsStriped(a) && IsStriped(b)) return true;
                    if (grid[x, y] < 0 || grid[nx, ny] < 0) continue;

                    int tmp = grid[x, y];
                    grid[x, y] = grid[nx, ny];
                    grid[nx, ny] = tmp;
                    bool valid = HasRunInGrid(grid, nx, ny) || HasRunInGrid(grid, x, y);
                    tmp = grid[x, y];
                    grid[x, y] = grid[nx, ny];
                    grid[nx, ny] = tmp;
                    if (valid) return true;
                }
            }
        }
        return false;
    }

    private void ShuffleBoard()
    {
        ClearHint();
        List<GameSweet> colored = new List<GameSweet>();
        for (int y = 0; y < yRow; y++)
            for (int x = 0; x < xColumn; x++)
            {
                GameSweet s = sweets[x, y];
                if (s != null && s.CanMove() && s.CanColor() && s.ColorComponent1 != null && s.Type != SweetsType.RAINBOWCANDY)
                    colored.Add(s);
            }
        if (colored.Count == 0) return;

        int numColors = Mathf.Max(1, colored[0].ColorComponent1.NUMColors);
        int[,] generated = null;
        for (int attempt = 0; attempt < 60 && generated == null; attempt++)
        {
            int[,] candidate = new int[xColumn, yRow];
            for (int y = 0; y < yRow; y++)
                for (int x = 0; x < xColumn; x++)
                    candidate[x, y] = -1;

            for (int y = 0; y < yRow; y++)
            {
                for (int x = 0; x < xColumn; x++)
                {
                    GameSweet s = sweets[x, y];
                    if (!(s != null && s.CanMove() && s.CanColor() && s.ColorComponent1 != null && s.Type != SweetsType.RAINBOWCANDY))
                        continue;

                    List<int> options = new List<int>();
                    for (int c = 0; c < numColors; c++) options.Add(c);
                    for (int i = 0; i < options.Count; i++)
                    {
                        int j = Random.Range(i, options.Count);
                        int tmp = options[i];
                        options[i] = options[j];
                        options[j] = tmp;
                    }
                    int chosen = options[0];
                    for (int i = 0; i < options.Count; i++)
                    {
                        if (!CreatesImmediateRun(candidate, x, y, options[i]))
                        {
                            chosen = options[i];
                            break;
                        }
                    }
                    candidate[x, y] = chosen;
                }
            }

            if (HasValidMoveOnGrid(candidate)) generated = candidate;
        }

        if (generated == null) return;

        for (int y = 0; y < yRow; y++)
        {
            for (int x = 0; x < xColumn; x++)
            {
                if (generated[x, y] < 0) continue;
                GameSweet s = sweets[x, y];
                if (s != null && s.CanColor() && s.ColorComponent1 != null)
                {
                    s.ColorComponent1.SetColor((ColorSweet.ColorType)generated[x, y]);
                }
            }
        }

        PlaySound(specialCreateAudio, Vector3.zero, 0.5f);
        SpawnRingEffect(Vector3.zero, new Color(1f, 0.95f, 0.7f), 0.6f, 1.4f);
        idleTime = 0f;
    }

    private void ConvertColorToStripe(ColorSweet.ColorType color, SweetsType stripeType)
    {
        for (int y = 0; y < yRow; y++)
        {
            for (int x = 0; x < xColumn; x++)
            {
                GameSweet s = sweets[x, y];
                if (s == null || s.Type != SweetsType.NORMAL || !s.CanColor() || s.ColorComponent1 == null) continue;
                if (s.ColorComponent1.Color != color) continue;

                Destroy(s.gameObject);
                GameSweet created = CreateNewSweet(x, y, stripeType);
                if (created != null && created.ColorComponent1 != null)
                {
                    created.ColorComponent1.SetColor(color);
                }
            }
        }
    }

    private void ShowToast(string message, float duration = 1.4f)
    {
        if (toastText == null) return;
        if (toastRoutine != null)
        {
            StopCoroutine(toastRoutine);
            toastRoutine = null;
        }
        toastRoutine = StartCoroutine(ToastRoutine(message, duration));
    }

    private IEnumerator ToastRoutine(string message, float duration)
    {
        toastText.text = message;
        Color c = toastText.color;
        c.a = 1f;
        toastText.color = c;
        yield return new WaitForSeconds(duration);

        float t = 0f;
        float fade = 0.35f;
        while (t < fade)
        {
            t += Time.deltaTime;
            c.a = 1f - Mathf.Clamp01(t / fade);
            toastText.color = c;
            yield return null;
        }
        c.a = 0f;
        toastText.color = c;
        toastRoutine = null;
    }
    #endregion

    //音效与特效
    #region 音效与特效
    private void PlaySound(AudioClip clip, Vector3 position, float volume)
    {
        if (clip != null && GameSettings.SfxEnabled) AudioSource.PlayClipAtPoint(clip, position, volume);
    }

    private Color GetEffectColor(ColorSweet.ColorType type)
    {
        switch (type)
        {
            case ColorSweet.ColorType.YELLOW: return new Color(1f, 0.86f, 0.3f);
            case ColorSweet.ColorType.PURPLE: return new Color(0.72f, 0.45f, 0.95f);
            case ColorSweet.ColorType.RED: return new Color(0.98f, 0.4f, 0.42f);
            case ColorSweet.ColorType.BLUE: return new Color(0.4f, 0.7f, 0.98f);
            case ColorSweet.ColorType.GREEN: return new Color(0.5f, 0.88f, 0.5f);
            case ColorSweet.ColorType.PINK: return new Color(1f, 0.6f, 0.78f);
            default: return Color.white;
        }
    }

    private void SpawnBurstEffect(Vector3 position, Color color, float startScale, float endScale)
    {
        if (glowEffectSprite == null) return;
        GameObject go = new GameObject("BurstFX");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = glowEffectSprite;
        sr.sortingOrder = 20;
        Color c = color;
        c.a = 0.8f;
        sr.color = c;
        go.transform.localScale = Vector3.one * startScale;
        StartCoroutine(FadeOutEffect(go, sr, Vector3.one * startScale, Vector3.one * endScale, 0.35f));
    }

    private void SpawnRingEffect(Vector3 position, Color color, float startScale, float endScale)
    {
        if (ringEffectSprite == null) return;
        GameObject go = new GameObject("RingFX");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ringEffectSprite;
        sr.sortingOrder = 19;
        Color c = color;
        c.a = 0.85f;
        sr.color = c;
        go.transform.localScale = Vector3.one * startScale;
        StartCoroutine(FadeOutEffect(go, sr, Vector3.one * startScale, Vector3.one * endScale, 0.45f));
    }

    private void SpawnBeamEffect(int rowOrColumn, bool vertical, Color color)
    {
        if (beamEffectSprite == null) return;

        float boardCenterX = CorrectPosition(0, 0).x + (xColumn - 1) * 0.5f;
        float boardCenterY = CorrectPosition(0, 0).y - (yRow - 1) * 0.5f;

        GameObject go = new GameObject(vertical ? "ColumnBeamFX" : "RowBeamFX");
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = beamEffectSprite;
        sr.sortingOrder = 18;
        Color c = Color.Lerp(color, Color.white, 0.65f);
        c.a = 0.95f;
        sr.color = c;

        Vector2 spriteSize = beamEffectSprite.bounds.size;
        if (spriteSize.x < 0.001f || spriteSize.y < 0.001f) spriteSize = new Vector2(1f, 1f);
        float beamLength = Mathf.Max(xColumn, yRow) * 1.2f;
        float beamWidth = 1.45f;
        Vector3 startScale = new Vector3(beamLength / spriteSize.x, beamWidth / spriteSize.y, 1f);

        if (vertical)
        {
            go.transform.position = new Vector3(CorrectPosition(rowOrColumn, 0).x, boardCenterY, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }
        else
        {
            go.transform.position = new Vector3(boardCenterX, CorrectPosition(0, rowOrColumn).y, 0f);
            go.transform.localRotation = Quaternion.identity;
        }
        go.transform.localScale = startScale;
        Vector3 endScale = new Vector3(startScale.x * 1.06f, startScale.y * 0.6f, 1f);
        StartCoroutine(FadeOutEffect(go, sr, startScale, endScale, 0.28f));
    }

    private IEnumerator FadeOutEffect(GameObject go, SpriteRenderer sr, Vector3 startScale, Vector3 endScale, float duration)
    {
        float t = 0f;
        Color baseColor = sr != null ? sr.color : Color.white;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            if (go == null) yield break;
            go.transform.localScale = Vector3.Lerp(startScale, endScale, k);
            if (sr != null)
            {
                sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - k));
            }
            yield return null;
        }
        if (go != null) Destroy(go);
    }
    #endregion
}
