/// <summary>
/// Каждый выстрел выпускает клубы тумана, которые падают на пол и стелются по нему.
/// Что туман делает с людьми, описано в FogCloud и FogVictim на префабе облака.
/// Облако у каждого игрока своё, поэтому по сети оно не передаётся.
/// </summary>
[Title( "Module: Fog" ), Category( "Weapon Pack" ), Icon( "cloud" )]
public sealed class FogModule : PackModule
{
	/// <summary>Префаб с ParticleEffect. Он исчезает сам, когда рассеется последний клуб.</summary>
	[Property] public GameObject FogPrefab { get; set; }

	/// <summary>Ширина выросшего клуба, от середины до края.</summary>
	[Property] public float Size { get; set; } = 180f;

	/// <summary>Сколько клубов вылетает за один выстрел.</summary>
	[Property] public float Puffs { get; set; } = 2f;

	/// <summary>Непрозрачность одного клуба.</summary>
	[Property] public float Opacity { get; set; } = 0.8f;

	/// <summary>Сколько секунд живёт клуб.</summary>
	[Property] public float Life { get; set; } = 8f;

	/// <summary>Скорость вылета с полным магазином.</summary>
	[Property] public float FullSpeed { get; set; } = 600f;

	/// <summary>Скорость вылета, когда магазин почти пуст.</summary>
	[Property] public float EmptySpeed { get; set; } = 300f;

	/// <summary>Урон в секунду всем, кто стоит в тумане, и самому стрелку тоже.</summary>
	[Property] public float Damage { get; set; } = 5f;

	/// <summary>Какая часть скорости остаётся сразу после входа в туман.</summary>
	[Property] public float SlowSpeed { get; set; } = 0.6f;

	/// <summary>Через сколько секунд в тумане человек уже не может двигаться.</summary>
	[Property] public float BindTime { get; set; } = 5f;

	/// <summary>0 бирюзовый, 1 фиолетовый, посередине смесь.</summary>
	[Property] public float Hue { get; set; } = 1f;

	static readonly Color Turquoise = new( 0.21f, 0.88f, 0.75f );
	static readonly Color Violet = new( 0.66f, 0.32f, 1f );

	// Насколько соседние клубы отличаются по цвету
	const float HueSpread = 0.35f;

	// Во сколько раз клуб ниже, чем шире: туман лежит на полу, а не висит шаром
	const float Flatness = 0.35f;

	// Облако этого оружия на компьютере этого игрока. Живёт отдельно от оружия, чтобы туман не пропадал из воздуха.
	ParticleEffect _fog;

	public override void OnShot( PackWeapon weapon, Vector3 muzzle, Vector3 direction )
	{
		if ( !_fog.IsValid() )
			_fog = SpawnFog( muzzle );

		if ( !_fog.IsValid() ) return;

		var cloud = _fog.GetComponent<FogCloud>();
		if ( cloud.IsValid() )
		{
			cloud.Damage = Damage;
			cloud.SlowSpeed = SlowSpeed;
			cloud.BindTime = BindTime;
			cloud.Attacker = weapon.GetAttacker();
			cloud.Weapon = weapon.GameObject;
		}

		// Движок умеет только растягивать клуб в ширину, поэтому делаем его низким и растягиваем обратно
		_fog.Stretch = 1f - 1f / Flatness;
		_fog.Tint = Color.White.WithAlpha( Opacity );
		_fog.Gradient = new ParticleGradient
		{
			Type = ParticleGradient.ValueType.Range,
			Evaluation = ParticleGradient.EvaluationType.Particle,
			ConstantA = HueColor( Hue - HueSpread ),
			ConstantB = HueColor( Hue + HueSpread )
		};

		var count = (int)MathF.Round( Puffs );

		// При частой стрельбе клубы живут меньше, иначе упрёмся в предел частиц и туман начнёт прерываться
		var life = MathF.Min( Life, _fog.MaxParticles * weapon.PrimaryDelay / MathF.Max( count, 1 ) * 0.8f );

		// Срок задаётся всему облаку: у отдельной частицы движок каждый кадр пересчитывает его заново
		_fog.Lifetime = new ParticleFloat( life * 0.8f, life * 1.2f );

		var speed = MathX.Lerp( EmptySpeed, FullSpeed, GetClipFraction( weapon ) );

		for ( var i = 0; i < count && !_fog.IsFull; i++ )
		{
			var puff = _fog.Emit( muzzle, (float)i / count );
			puff.Velocity = (direction + Vector3.Random * 0.12f) * speed * Game.Random.Float( 0.85f, 1.15f );
			puff.StartScale = Size * Flatness * Game.Random.Float( 0.8f, 1.2f );
		}
	}

	/// <summary>
	/// 1 при первом выстреле из полного магазина, 0 при последнем. Патрон к этому моменту уже потрачен.
	/// </summary>
	static float GetClipFraction( PackWeapon weapon )
	{
		if ( weapon.PrimaryClipSize <= 1 ) return 1f;
		return Math.Clamp( weapon.Clip1 / (weapon.PrimaryClipSize - 1f), 0f, 1f );
	}

	ParticleEffect SpawnFog( Vector3 position )
	{
		if ( !FogPrefab.IsValid() ) return null;

		var go = FogPrefab.Clone( position );
		go.Flags |= GameObjectFlags.NotSaved;
		return go.GetComponent<ParticleEffect>();
	}

	static Color HueColor( float hue ) => Color.Lerp( Turquoise, Violet, Math.Clamp( hue, 0f, 1f ) );

	public override List<PackTunable> GetTunables()
	{
		return new List<PackTunable>
		{
			new( "fog.size", "Туман", "Размер облака", 40f, 500f, 10f, () => Size, v => Size = v ),
			new( "fog.puffs", "Туман", "Клубов за выстрел", 1f, 6f, 1f, () => Puffs, v => Puffs = v ),
			new( "fog.opacity", "Туман", "Густота", 0.05f, 1f, 0.05f, () => Opacity, v => Opacity = v ),
			new( "fog.life", "Туман", "Сколько висит, сек", 1f, 30f, 1f, () => Life, v => Life = v ),
			new( "fog.speed.full", "Туман", "Скорость с полным магазином", 100f, 3000f, 50f, () => FullSpeed, v => FullSpeed = v ),
			new( "fog.speed.empty", "Туман", "Скорость с пустым магазином", 100f, 3000f, 50f, () => EmptySpeed, v => EmptySpeed = v ),
			new( "fog.hue", "Туман", "Цвет (0 бирюзовый, 1 фиолетовый)", 0f, 1f, 0.05f, () => Hue, v => Hue = v ),
			new( "fog.damage", "Действие тумана", "Урон в секунду", 0f, 50f, 1f, () => Damage, v => Damage = v ),
			new( "fog.slow", "Действие тумана", "Скорость ходьбы в тумане (1 = обычная)", 0.1f, 1f, 0.05f, () => SlowSpeed, v => SlowSpeed = v ),
			new( "fog.bind", "Действие тумана", "Сковывает полностью через, сек", 1f, 20f, 0.5f, () => BindTime, v => BindTime = v ),
		};
	}
}
