/// <summary>
/// Каждый выстрел выпускает клубы тумана. Туман только рисуется: не наносит урон и ничего не толкает.
/// Каждый игрок рисует его у себя сам, поэтому по сети облака не передаются.
/// </summary>
[Title( "Module: Fog" ), Category( "Weapon Pack" ), Icon( "cloud" )]
public sealed class FogModule : PackModule
{
	/// <summary>Префаб с ParticleEffect. Он исчезает сам, когда рассеется последний клуб.</summary>
	[Property] public GameObject FogPrefab { get; set; }

	/// <summary>Размер выросшего клуба.</summary>
	[Property] public float Size { get; set; } = 180f;

	/// <summary>Сколько клубов вылетает за один выстрел.</summary>
	[Property] public float Puffs { get; set; } = 2f;

	/// <summary>Непрозрачность одного клуба.</summary>
	[Property] public float Opacity { get; set; } = 0.8f;

	/// <summary>Сколько секунд живёт клуб.</summary>
	[Property] public float Life { get; set; } = 8f;

	/// <summary>Скорость вылета. Чем она выше, тем дальше улетает туман.</summary>
	[Property] public float Speed { get; set; } = 900f;

	/// <summary>0 бирюзовый, 1 фиолетовый, посередине смесь.</summary>
	[Property] public float Hue { get; set; } = 0.5f;

	static readonly Color Turquoise = new( 0.21f, 0.88f, 0.75f );
	static readonly Color Violet = new( 0.66f, 0.32f, 1f );

	// Насколько соседние клубы отличаются по цвету
	const float HueSpread = 0.35f;

	// Облако этого оружия на компьютере этого игрока. Живёт отдельно от оружия, чтобы туман не пропадал из воздуха.
	ParticleEffect _fog;

	public override void OnShot( PackWeapon weapon, Vector3 muzzle, Vector3 direction )
	{
		if ( !_fog.IsValid() )
			_fog = SpawnFog( muzzle );

		if ( !_fog.IsValid() ) return;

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

		for ( var i = 0; i < count && !_fog.IsFull; i++ )
		{
			var puff = _fog.Emit( muzzle, (float)i / count );
			puff.Velocity = (direction + Vector3.Random * 0.12f) * Speed * Game.Random.Float( 0.7f, 1.1f );
			puff.StartScale = Size * Game.Random.Float( 0.8f, 1.2f );
		}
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
			new( "fog.speed", "Туман", "Скорость вылета", 100f, 3000f, 50f, () => Speed, v => Speed = v ),
			new( "fog.hue", "Туман", "Цвет (0 бирюзовый, 1 фиолетовый)", 0f, 1f, 0.05f, () => Hue, v => Hue = v ),
		};
	}
}
