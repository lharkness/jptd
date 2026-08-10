using System.Collections.Generic;
using UnityEngine;

public sealed class JurassicTowerDefense : MonoBehaviour
{
    const float MapLeft = 30, MapTop = 30, MapSize = 640;
    const float TowerRange = 128, ProjectileSpeed = 140, EnemySpeed = 52;
    const int TowerDamage = 10, TowerMaxHp = 10, EnemyMaxHp = 50, WaveSize = 10, BaseMaxHp = 10;
    static readonly Vector2 Spawn = new(60, 55), Base = new(610, 610);

    sealed class Enemy
    {
        public Vector2 pos = Spawn;
        public int hp = EnemyMaxHp;
        public bool alive = true, atBase;
        public readonly Dictionary<Tower, float> towerAttackCooldowns = new();
    }
    sealed class Tower { public Vector2 pos; public int hp = TowerMaxHp; public Enemy target; }
    sealed class Projectile { public Vector2 pos, destination; public Enemy target; }

    readonly List<Enemy> enemies = new();
    readonly List<Tower> towers = new();
    readonly List<Projectile> projectiles = new();
    Material lineMaterial;
    Texture2D white;
    GUIStyle title, heading, body, messageStyle;
    int spawned, defeated, currency, baseHp = BaseMaxHp;
    float spawnTimer, attackTimer;
    bool gameOver, victory;
    string message = "Click inside the map to place towers.";

    [RuntimeInitializeOnLoadMethod]
    static void Bootstrap()
    {
        if (FindObjectOfType<JurassicTowerDefense>() != null) return;
        var go = new GameObject("Jurassic Tower Defense");
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = C("#0E130F");
        camera.orthographic = true;
        go.AddComponent<JurassicTowerDefense>();
    }

    void Awake()
    {
        Application.targetFrameRate = 120;
        white = Texture2D.whiteTexture;
        var shader = Shader.Find("Hidden/Internal-Colored");
        lineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        lineMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        lineMaterial.SetInt("_ZWrite", 0);
        SpawnEnemy();
    }

    void SetupStyles()
    {
        title = Style(25, C("#D8E9BB"));
        heading = Style(19, C("#D8E9BB"));
        body = Style(16, Color.white);
        messageStyle = Style(16, C("#E8F1DF"));
        messageStyle.wordWrap = true;
    }

    static GUIStyle Style(int size, Color color) => new(GUI.skin.label) { fontSize = size, normal = { textColor = color } };

    void Update()
    {
        float dt = Time.deltaTime;
        UpdateProjectiles(dt);
        if (Input.GetKeyDown(KeyCode.R)) ResetGame();
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
        if (Input.GetMouseButtonDown(0)) TryPlaceTower(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
        if (gameOver || victory) return;

        if (spawned < WaveSize)
        {
            spawnTimer += dt;
            while (spawnTimer >= 2f && spawned < WaveSize) { spawnTimer -= 2f; SpawnEnemy(); }
        }
        foreach (var enemy in enemies)
        {
            if (!enemy.alive) continue;

            var contactedTowers = new List<Tower>(enemy.towerAttackCooldowns.Keys);
            foreach (var tower in contactedTowers)
                enemy.towerAttackCooldowns[tower] -= dt;

            if (enemy.atBase) continue;
            Vector2 previousPosition = enemy.pos;
            enemy.pos = Vector2.MoveTowards(enemy.pos, Base, EnemySpeed * dt);
            DamageTouchedTowers(enemy, previousPosition, enemy.pos);
            if (Vector2.Distance(enemy.pos, Base) <= 24) { enemy.pos = Base; enemy.atBase = true; message = "An enemy reached the base!"; }
        }
        attackTimer += dt;
        while (attackTimer >= 1f) { attackTimer -= 1f; CombatTick(); }
    }

    void SpawnEnemy()
    {
        enemies.Add(new Enemy()); spawned++;
        message = $"Enemy {spawned} of {WaveSize} arrived.";
    }

    void CombatTick()
    {
        int hits = 0;
        foreach (var tower in towers)
        {
            if (tower.hp <= 0) continue;
            var target = AcquireTarget(tower);
            if (target == null) continue;
            projectiles.Add(new Projectile { pos = tower.pos, destination = target.pos, target = target });
            target.hp = Mathf.Max(0, target.hp - TowerDamage); hits++;
            if (target.hp == 0 && target.alive) { target.alive = false; defeated++; currency += EnemyMaxHp; }
        }
        if (hits > 0) message = $"{hits} tower shot(s) dealt {hits * TowerDamage} total damage.";

        int attackers = 0;
        foreach (var enemy in enemies) if (enemy.alive && enemy.atBase) attackers++;
        if (attackers > 0)
        {
            baseHp = Mathf.Max(0, baseHp - attackers);
            message = $"{attackers} enemy/enemies hit the base for {attackers} damage!";
            if (baseHp == 0) { gameOver = true; message = "Your base was destroyed. Game over! Press R to retry."; return; }
        }
        if (spawned == WaveSize && defeated == WaveSize) { victory = true; message = $"Wave cleared! You earned {currency} currency. Press R to play again."; }
    }

    void DamageTouchedTowers(Enemy enemy, Vector2 movementStart, Vector2 movementEnd)
    {
        foreach (var tower in towers)
        {
            if (tower.hp <= 0 || DistanceToSegment(tower.pos, movementStart, movementEnd) > 30)
                continue;

            enemy.towerAttackCooldowns.TryGetValue(tower, out float cooldown);
            if (cooldown > 0) continue;

            tower.hp = Mathf.Max(0, tower.hp - 1);
            enemy.towerAttackCooldowns[tower] = 1f;
            message = tower.hp == 0 ? "A tower was destroyed!" : "A passing enemy damaged a tower!";
        }
    }

    static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        if (lengthSquared <= Mathf.Epsilon) return Vector2.Distance(point, start);

        float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
        return Vector2.Distance(point, start + segment * t);
    }

    Enemy AcquireTarget(Tower tower)
    {
        if (tower.target != null && tower.target.alive && Vector2.Distance(tower.pos, tower.target.pos) <= TowerRange) return tower.target;
        tower.target = null; float best = float.PositiveInfinity;
        foreach (var enemy in enemies)
        {
            if (!enemy.alive || Vector2.Distance(tower.pos, enemy.pos) > TowerRange) continue;
            float distance = Vector2.Distance(enemy.pos, Base);
            if (distance < best) { best = distance; tower.target = enemy; }
        }
        return tower.target;
    }

    void UpdateProjectiles(float dt)
    {
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            var p = projectiles[i];
            if (p.target != null && p.target.alive) p.destination = p.target.pos;
            p.pos = Vector2.MoveTowards(p.pos, p.destination, ProjectileSpeed * dt);
            if (Vector2.Distance(p.pos, p.destination) <= 2) projectiles.RemoveAt(i);
        }
    }

    void TryPlaceTower(Vector2 p)
    {
        if (gameOver || victory) return;
        var inside = p.x >= MapLeft + 22 && p.x <= MapLeft + MapSize - 22 && p.y >= MapTop + 22 && p.y <= MapTop + MapSize - 22;
        if (!inside) message = "Place the tower inside the green map.";
        else if (Vector2.Distance(p, Base) < 55 || Vector2.Distance(p, Spawn) < 55) message = "Choose a spot away from the base and enemy spawn.";
        else
        {
            foreach (var tower in towers) if (Vector2.Distance(p, tower.pos) < 45) { message = "Leave some space between towers."; return; }
            towers.Add(new Tower { pos = p }); message = $"Tower {towers.Count} placed. All towers attack every clock tick.";
        }
    }

    void ResetGame()
    {
        enemies.Clear(); towers.Clear(); projectiles.Clear(); spawned = defeated = currency = 0; baseHp = BaseMaxHp;
        spawnTimer = attackTimer = 0; gameOver = victory = false; message = "Click inside the map to place towers."; SpawnEnemy();
    }

    void OnPostRender()
    {
        lineMaterial.SetPass(0); GL.PushMatrix(); GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        Quad(new Rect(MapLeft, MapTop, MapSize, MapSize), C("#244B2D"));
        Outline(new Rect(MapLeft, MapTop, MapSize, MapSize), C("#76A86F"), 3);
        Dashed(Spawn, Base, C("#CCC77A", .55f), 12, 12, 4);
        Circle(Spawn, 24, C("#8E3B46"), 32); Ring(Spawn, 24, C("#F0A1A8"), 3);
        Quad(new Rect(Base.x - 27, Base.y - 27, 54, 54), C("#3F7BC1")); Outline(new Rect(Base.x - 27, Base.y - 27, 54, 54), C("#A8D4FF"), 3);
        foreach (var tower in towers) { Circle(tower.pos, TowerRange, C("#73BFF2", .08f), 48); Ring(tower.pos, TowerRange, C("#8CD1FF", .45f), 2); Circle(tower.pos, 20, tower.hp > 0 ? C("#E0A42B") : C("#555555"), 28); Ring(tower.pos, 20, C("#FFE19A"), 3); Health(tower.pos + new Vector2(-24, -34), tower.hp, TowerMaxHp, C("#E0A42B")); }
        foreach (var enemy in enemies) if (enemy.alive) { Circle(enemy.pos, 16, C("#D65353"), 24); Ring(enemy.pos, 16, C("#FFD0C8"), 2); Health(enemy.pos + new Vector2(-24, -30), enemy.hp, EnemyMaxHp, C("#E35454")); }
        foreach (var p in projectiles) { Circle(p.pos, 5, C("#FFF36B"), 16); Ring(p.pos, 5, C("#FFFBD1"), 1.5f); }
        GL.PopMatrix();
    }

    void OnGUI()
    {
        // GUI.skin is only available while Unity is processing an OnGUI event.
        // Initialize these styles lazily instead of accessing the skin in Awake.
        if (body == null) SetupStyles();

        GUI.Label(new Rect(Base.x - 20, Base.y - 10, 50, 25), "BASE", new GUIStyle(body) { fontSize = 14 });
        float x = 700;
        GUI.Label(new Rect(x, 45, 190, 34), "JURASSIC TD", title);
        GUI.Label(new Rect(x, 90, 190, 28), "Wave", new GUIStyle(heading) { normal = { textColor = C("#FFB3B3") } });
        Label(x, 120, $"Spawned: {spawned} / {WaveSize}"); Label(x, 144, $"Alive: {LivingCount()}"); Label(x, 168, $"Defeated: {defeated}");
        GUI.Label(new Rect(x, 205, 190, 28), $"Towers: {towers.Count}", new GUIStyle(heading) { normal = { textColor = C("#FFE19A") } });
        Label(x, 235, "Range: 4 units"); Label(x, 259, "Damage: 10/tick"); Label(x, 283, "HP: 10 each");
        GUI.Label(new Rect(x, 320, 190, 28), "Base", new GUIStyle(heading) { normal = { textColor = C("#A8D4FF") } });
        Label(x, 350, $"HP: {baseHp} / {BaseMaxHp}"); Label(x, 374, $"Currency: {currency}");
        GUI.Label(new Rect(x, 410, 190, 28), "Controls", heading); Label(x, 440, "Click: place tower"); Label(x, 464, "R: restart"); Label(x, 488, "Esc: quit");
        GUI.color = C("#0A120D", .9f); GUI.DrawTexture(new Rect(690, 530, 195, 120), white); GUI.color = Color.white;
        GUI.Box(new Rect(690, 530, 195, 120), GUIContent.none); GUI.Label(new Rect(702, 545, 170, 95), message, messageStyle);
    }

    void Label(float x, float y, string text) => GUI.Label(new Rect(x, y, 190, 25), text, body);
    int LivingCount() { int count = 0; foreach (var e in enemies) if (e.alive) count++; return count; }
    static Color C(string hex, float alpha = 1) { ColorUtility.TryParseHtmlString(hex, out var c); c.a = alpha; return c; }
    void Health(Vector2 p, int value, int max, Color color) { Quad(new Rect(p.x, p.y, 48, 7), C("#241F24")); Quad(new Rect(p.x + 1, p.y + 1, 46f * value / max, 5), color); }
    void Quad(Rect r, Color c) { GL.Begin(GL.QUADS); GL.Color(c); GL.Vertex3(r.xMin, r.yMin, 0); GL.Vertex3(r.xMax, r.yMin, 0); GL.Vertex3(r.xMax, r.yMax, 0); GL.Vertex3(r.xMin, r.yMax, 0); GL.End(); }
    void Outline(Rect r, Color c, float w) { Quad(new Rect(r.x, r.y, r.width, w), c); Quad(new Rect(r.x, r.yMax - w, r.width, w), c); Quad(new Rect(r.x, r.y, w, r.height), c); Quad(new Rect(r.xMax - w, r.y, w, r.height), c); }
    void Circle(Vector2 p, float radius, Color c, int segments) { GL.Begin(GL.TRIANGLES); GL.Color(c); for (int i = 0; i < segments; i++) { float a = i * Mathf.PI * 2 / segments, b = (i + 1) * Mathf.PI * 2 / segments; GL.Vertex3(p.x, p.y, 0); GL.Vertex3(p.x + Mathf.Cos(a) * radius, p.y + Mathf.Sin(a) * radius, 0); GL.Vertex3(p.x + Mathf.Cos(b) * radius, p.y + Mathf.Sin(b) * radius, 0); } GL.End(); }
    void Ring(Vector2 p, float radius, Color c, float width) { GL.Begin(GL.QUADS); GL.Color(c); const int n = 48; for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n; Vector2 ao = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, bo = p + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, ai = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius - width), bi = p + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * (radius - width); GL.Vertex(ao); GL.Vertex(bo); GL.Vertex(bi); GL.Vertex(ai); } GL.End(); }
    void Dashed(Vector2 a, Vector2 b, Color c, float dash, float gap, float width) { Vector2 d = (b - a).normalized; float length = Vector2.Distance(a, b); for (float at = 0; at < length; at += dash + gap) { Vector2 s = a + d * at, e = a + d * Mathf.Min(at + dash, length), n = new Vector2(-d.y, d.x) * width * .5f; GL.Begin(GL.QUADS); GL.Color(c); GL.Vertex(s + n); GL.Vertex(e + n); GL.Vertex(e - n); GL.Vertex(s - n); GL.End(); } }
}
