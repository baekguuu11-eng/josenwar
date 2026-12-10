using System;
using System.Collections.Generic;
using System.Globalization;

namespace JoseonWar.Data
{
    /// <summary>
    /// units.csv를 읽고 검증한다(엑셀 'CSV 내보내기' 시트의 52열).
    /// 검사: 열 이름(빠짐·중복·모르는 열), 빈 칸, 숫자 형식, 범위, 정해진 글자 값, unit_id 중복, 열 사이 관계.
    /// 범위 값은 게임 수치가 아니라 '입력 실수'를 잡기 위한 넉넉한 한계다. 실제 수치는 전부 CSV에 있다.
    /// </summary>
    public sealed class UnitTypeLoader
    {
        public const string FileName = "units.csv";

        static readonly string[] Columns =
        {
            "unit_id", "faction", "tier", "type", "count", "hp", "melee_attack", "ranged_attack", "pierce",
            "melee_defense", "armor_ranged_def", "shield_ranged_def", "melee_range", "ranged_range",
            "melee_interval", "reload_time", "accuracy", "projectiles", "aoe_radius", "walk_speed", "run_speed",
            "stamina_max", "stamina_walk", "stamina_run", "stamina_fight", "stamina_recover", "morale_max",
            "rout_threshold", "morale_recover", "shock_sensitivity", "anti_cavalry", "charge_mult", "mass",
            "cube_width", "ballistic", "projectile_speed", "scatter", "fire_rows", "move_fire", "deploy_time",
            "gap_min", "gap_base", "gap_max", "max_rows", "special_formation", "speed_variance", "start_delay",
            "slot_offset", "bravery_variance", "trail", "cost", "intro_year",
        };

        static readonly string[] Factions = { "joseon", "japan" };
        static readonly string[] Tiers = { "horde", "line", "elite", "light_cav", "medium_cav", "heavy_cav", "artillery" };
        static readonly string[] Categories = { "melee", "ranged", "gunpowder", "cavalry", "artillery" };
        static readonly string[] Ballistics = { "none", "direct", "arc", "spread" };
        static readonly string[] MoveFires = { "none", "no", "yes" };
        static readonly string[] SpecialFormations = { "shieldwall", "square", "wedge" };
        static readonly string[] Trails = { "none", "arrow", "ball", "mortar", "muzzle", "pyeonjeon", "rocket", "shot" };

        readonly DataErrors errors;
        readonly Dictionary<string, int> columnIndex = new Dictionary<string, int>();
        CsvRow row;

        UnitTypeLoader(DataErrors errors)
        {
            this.errors = errors;
        }

        /// <summary>오류가 하나라도 있으면 null을 돌려준다(오류는 errors에 쌓인다).</summary>
        public static UnitTypeTable Load(string csvText, DataErrors errors)
        {
            int before = errors.Count;
            var loader = new UnitTypeLoader(errors);
            UnitType[] types = loader.Read(csvText);
            return errors.Count == before ? new UnitTypeTable(types) : null;
        }

        UnitType[] Read(string csvText)
        {
            List<CsvRow> rows = CsvParser.Parse(csvText, FileName, errors);
            if (rows.Count == 0)
            {
                errors.Add(FileName, 0, null, "파일이 비어 있습니다");
                return Array.Empty<UnitType>();
            }
            if (!ReadHeader(rows[0])) return Array.Empty<UnitType>();
            if (rows.Count == 1) errors.Add(FileName, 0, null, "부대 종류가 한 줄도 없습니다");

            var types = new List<UnitType>(rows.Count - 1);
            var seen = new Dictionary<string, int>();
            for (int r = 1; r < rows.Count; r++)
            {
                row = rows[r];
                if (row.Fields.Length != Columns.Length)
                {
                    errors.Add(FileName, row.Line, null,
                        "칸 수가 " + row.Fields.Length + "개입니다(머리글은 " + Columns.Length + "개). 쉼표나 따옴표를 확인하세요");
                    continue;
                }

                UnitType u = ReadRow();
                if (u.UnitId.Length > 0)
                {
                    if (seen.TryGetValue(u.UnitId, out int firstLine))
                        errors.Add(FileName, row.Line, "unit_id", "'" + u.UnitId + "'가 " + firstLine + "번째 줄과 중복됩니다");
                    else
                        seen[u.UnitId] = row.Line;
                }
                types.Add(u);
            }
            return types.ToArray();
        }

        bool ReadHeader(CsvRow header)
        {
            bool ok = true;
            for (int i = 0; i < header.Fields.Length; i++)
            {
                string name = header.Fields[i].Trim();
                if (columnIndex.ContainsKey(name))
                {
                    errors.Add(FileName, header.Line, name, "같은 열 이름이 두 번 있습니다");
                    ok = false;
                }
                else if (Array.IndexOf(Columns, name) < 0)
                {
                    errors.Add(FileName, header.Line, name, "모르는 열 이름입니다(오타인지 확인하세요)");
                    ok = false;
                }
                columnIndex[name] = i;
            }
            for (int i = 0; i < Columns.Length; i++)
            {
                if (!columnIndex.ContainsKey(Columns[i]))
                {
                    errors.Add(FileName, header.Line, Columns[i], "열이 없습니다");
                    ok = false;
                }
            }
            return ok;
        }

        UnitType ReadRow()
        {
            var u = new UnitType { Line = row.Line };

            u.UnitId = Id("unit_id");
            u.Faction = Choice("faction", Factions);
            u.Tier = Choice("tier", Tiers);
            u.Category = Choice("type", Categories);
            u.Count = Int("count", 1, 5000);

            u.Hp = Num("hp", 1f, 10000f);
            u.MeleeAttack = Num("melee_attack", 0f, 1000f);
            u.RangedAttack = Num("ranged_attack", 0f, 1000f);
            u.Pierce = Num("pierce", 0f, 1000f);
            u.MeleeDefense = Num("melee_defense", 0f, 1000f);
            u.ArmorRangedDef = Num("armor_ranged_def", 0f, 1000f);
            u.ShieldRangedDef = Num("shield_ranged_def", 0f, 1000f);
            u.MeleeRange = Num("melee_range", 0.1f, 20f);
            u.RangedRange = Num("ranged_range", 0f, 2000f);
            u.MeleeInterval = Num("melee_interval", 0.1f, 60f);
            u.ReloadTime = Num("reload_time", 0f, 600f);
            u.Accuracy = Num("accuracy", 0f, 100f);
            u.Projectiles = Int("projectiles", 0, 1000);
            u.AoeRadius = Num("aoe_radius", 0f, 100f);

            u.WalkSpeed = Num("walk_speed", 0.1f, 20f);
            u.RunSpeed = Num("run_speed", 0f, 30f);
            u.StaminaMax = Num("stamina_max", 1f, 1000f);
            u.StaminaWalk = Num("stamina_walk", 0f, 100f);
            u.StaminaRun = Num("stamina_run", 0f, 100f);
            u.StaminaFight = Num("stamina_fight", 0f, 100f);
            u.StaminaRecover = Num("stamina_recover", 0f, 100f);

            u.MoraleMax = Num("morale_max", 1f, 200f);
            u.RoutThreshold = Num("rout_threshold", 0f, 200f);
            u.MoraleRecover = Num("morale_recover", 0f, 100f);
            u.ShockSensitivity = Num("shock_sensitivity", 0f, 10f);
            u.AntiCavalry = Num("anti_cavalry", 0f, 10f);
            u.ChargeMult = Num("charge_mult", 0f, 10f);
            u.Mass = Num("mass", 0.1f, 100f);
            u.CubeWidth = Num("cube_width", 0.1f, 10f);

            u.Ballistic = Choice("ballistic", Ballistics);
            u.ProjectileSpeed = Num("projectile_speed", 0f, 5000f);
            u.Scatter = Num("scatter", 0f, 100f);
            u.FireRows = Int("fire_rows", 0, 20);
            u.MoveFire = Choice("move_fire", MoveFires);
            u.DeployTime = Num("deploy_time", 0f, 600f);

            u.GapMin = Num("gap_min", 0.1f, 20f);
            u.GapBase = Num("gap_base", 0.1f, 20f);
            u.GapMax = Num("gap_max", 0.1f, 20f);
            u.MaxRows = Int("max_rows", 1, 100);
            u.SpecialFormation = Formations("special_formation");

            u.SpeedVariance = Num("speed_variance", 0f, 100f);
            u.StartDelay = Num("start_delay", 0f, 60f);
            u.SlotOffset = Num("slot_offset", 0f, 5f);
            u.BraveryVariance = Num("bravery_variance", 0f, 100f);

            u.Trail = Choice("trail", Trails);
            u.Cost = Num("cost", 0f, 100000f);
            u.IntroYear = Text("intro_year");

            CheckRelations(u);
            return u;
        }

        // 열 사이 관계. 빈 칸·형식 오류가 이미 난 값(NaN)은 건너뛴다.
        void CheckRelations(UnitType u)
        {
            if (Valid(u.GapMin, u.GapBase) && u.GapMin > u.GapBase)
                errors.Add(FileName, row.Line, "gap_min", "최소 간격(" + Fmt(u.GapMin) + ")이 기본 간격(" + Fmt(u.GapBase) + ")보다 큽니다");
            if (Valid(u.GapBase, u.GapMax) && u.GapBase > u.GapMax)
                errors.Add(FileName, row.Line, "gap_base", "기본 간격(" + Fmt(u.GapBase) + ")이 최대 간격(" + Fmt(u.GapMax) + ")보다 큽니다");
            if (Valid(u.GapMin, u.CubeWidth) && u.GapMin < u.CubeWidth)
                errors.Add(FileName, row.Line, "gap_min", "최소 간격(" + Fmt(u.GapMin) + ")이 큐브 폭(" + Fmt(u.CubeWidth) + ")보다 작아 큐브가 겹칩니다");
            if (Valid(u.RunSpeed, u.WalkSpeed) && u.RunSpeed > 0f && u.RunSpeed < u.WalkSpeed)
                errors.Add(FileName, row.Line, "run_speed", "달리기 속도(" + Fmt(u.RunSpeed) + ")가 걷기 속도(" + Fmt(u.WalkSpeed) + ")보다 느립니다(달리기 불가면 0)");
            if (Valid(u.RoutThreshold, u.MoraleMax) && u.RoutThreshold >= u.MoraleMax)
                errors.Add(FileName, row.Line, "rout_threshold", "패주 임계가 최대 사기 이상입니다");
            if (u.UnitId.Length > 0 && u.Faction.Length > 0 && !u.UnitId.StartsWith(u.Faction + "_", StringComparison.Ordinal))
                errors.Add(FileName, row.Line, "unit_id", "'" + u.UnitId + "'가 진영 이름(" + u.Faction + "_)으로 시작하지 않습니다");
        }

        // ---- 칸 읽기 ----

        string Cell(string column)
        {
            return row.Fields[columnIndex[column]].Trim();
        }

        float Num(string column, float min, float max)
        {
            string s = Cell(column);
            if (s.Length == 0) { errors.Add(FileName, row.Line, column, "빈 칸"); return float.NaN; }
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v) || float.IsInfinity(v))
            {
                errors.Add(FileName, row.Line, column, "숫자가 아닙니다('" + s + "')");
                return float.NaN;
            }
            if (v < min || v > max)
            {
                errors.Add(FileName, row.Line, column, "값 " + s + "이(가) 허용 범위 " + Fmt(min) + "~" + Fmt(max) + " 밖입니다");
                return float.NaN;
            }
            return v;
        }

        int Int(string column, int min, int max)
        {
            float v = Num(column, min, max);
            if (float.IsNaN(v)) return 0;
            if (v != (float)Math.Floor(v))
            {
                errors.Add(FileName, row.Line, column, "정수여야 합니다('" + Cell(column) + "')");
                return 0;
            }
            return (int)v;
        }

        string Text(string column)
        {
            string s = Cell(column);
            if (s.Length == 0) errors.Add(FileName, row.Line, column, "빈 칸");
            return s;
        }

        string Choice(string column, string[] allowed)
        {
            string s = Text(column);
            if (s.Length > 0 && Array.IndexOf(allowed, s) < 0)
            {
                errors.Add(FileName, row.Line, column, "'" + s + "'은(는) 쓸 수 없는 값입니다. 가능: " + string.Join(", ", allowed));
                return "";
            }
            return s;
        }

        string Id(string column)
        {
            string s = Text(column);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool ok = (c >= 'a' && c <= 'z') || c == '_' || (i > 0 && c >= '0' && c <= '9');
                if (!ok)
                {
                    errors.Add(FileName, row.Line, column, "'" + s + "'에 쓸 수 없는 글자가 있습니다(영문 소문자·숫자·_만)");
                    return "";
                }
            }
            return s;
        }

        // "none" 또는 shieldwall/square/wedge를 ;로 이은 값
        string Formations(string column)
        {
            string s = Text(column);
            if (s.Length == 0 || s == "none") return s;
            string[] parts = s.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                if (Array.IndexOf(SpecialFormations, parts[i]) < 0)
                {
                    errors.Add(FileName, row.Line, column,
                        "'" + parts[i] + "'은(는) 쓸 수 없는 진형입니다. 가능: none 또는 " + string.Join(", ", SpecialFormations) + "(여러 개는 ;로 연결)");
                    return "";
                }
            }
            return s;
        }

        static bool Valid(float a, float b) => !float.IsNaN(a) && !float.IsNaN(b);

        static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
