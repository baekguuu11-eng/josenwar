namespace JoseonWar.Data
{
    /// <summary>
    /// 부대 종류 하나의 스탯(units.csv 한 줄). 병사는 이 종류의 번호(Index)만 가진다.
    /// 열 의미는 엑셀 '속성 설명' 시트를 따른다. 시작할 때 한 번 채우고 이후 바꾸지 않는다.
    /// 글자 열(faction, type 등)은 지금은 검증된 문자열로 두고, 쓰는 단계에서 번호로 바꾼다.
    /// </summary>
    public sealed class UnitType
    {
        public int Index;
        public int Line;

        // 기본
        public string UnitId;
        public string Faction;
        public string Tier;
        public string Category;      // type 열
        public int Count;

        // 전투
        public float Hp;
        public float MeleeAttack;
        public float RangedAttack;
        public float Pierce;
        public float MeleeDefense;
        public float ArmorRangedDef;
        public float ShieldRangedDef;
        public float MeleeRange;
        public float RangedRange;
        public float MeleeInterval;
        public float ReloadTime;
        public float Accuracy;
        public int Projectiles;
        public float AoeRadius;

        // 이동·스태미나
        public float WalkSpeed;
        public float RunSpeed;
        public float StaminaMax;
        public float StaminaWalk;
        public float StaminaRun;
        public float StaminaFight;
        public float StaminaRecover;

        // 사기·충돌
        public float MoraleMax;
        public float RoutThreshold;
        public float MoraleRecover;
        public float ShockSensitivity;
        public float AntiCavalry;
        public float ChargeMult;
        public float Mass;
        public float CubeWidth;

        // 원거리
        public string Ballistic;
        public float ProjectileSpeed;
        public float Scatter;
        public int FireRows;
        public string MoveFire;
        public float DeployTime;

        // 대형
        public float GapMin;
        public float GapBase;
        public float GapMax;
        public int MaxRows;
        public string SpecialFormation;

        // 개인 성향
        public float SpeedVariance;  // ±%
        public float StartDelay;     // 초(최대)
        public float SlotOffset;     // ±m
        public float BraveryVariance;

        // 기타
        public string Trail;
        public float Cost;
        public string IntroYear;
    }
}
