/// <summary>
/// Висит на игроке или NPC, пока он горит. Огонь каждый рисует у себя сам, а урон считает только хост.
/// Повторный поджог не складывается, а начинает горение заново.
/// </summary>
[Title( "Fire Victim" ), Category( "Weapon Pack" ), Icon( "local_fire_department" )]
public sealed class FireVictim : Component
{
	const float DamageInterval = 0.5f;

	/// <summary>Цвет обычного рыжего огня.</summary>
	public const float NormalHue = 30f;

	// Насколько языки пламени отличаются друг от друга оттенком
	const float HueSpread = 6f;

	// Чуть меньше единицы, чтобы раскалённая середина светлела
	const float Saturation = 0.86f;

	float _damage;
	int _ticksLeft;
	GameObject _attacker;
	GameObject _weapon;
	GameObject _flames;
	float _hue;

	TimeSince _damaged;

	protected override void OnAwake()
	{
		// У каждого свой, по сети и в сохранения он не идёт
		Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
	}

	public void Ignite( GameObject firePrefab, float damagePerSecond, float seconds, float hue, GameObject attacker, GameObject weapon )
	{
		_damage = damagePerSecond * DamageInterval;
		_ticksLeft = (int)MathF.Round( seconds / DamageInterval );
		_attacker = attacker;
		_weapon = weapon;
		_damaged = 0;

		// Уже горящий огонь заменяем, только если с тех пор поменяли цвет
		if ( _flames.IsValid() && _hue != hue )
		{
			_flames.Destroy();
			_flames = null;
		}

		if ( !_flames.IsValid() )
			_flames = SpawnFlames( firePrefab, hue );

		_hue = hue;
	}

	protected override void OnFixedUpdate()
	{
		if ( _damaged < DamageInterval ) return;
		_damaged = 0;
		_ticksLeft--;

		if ( Networking.IsHost )
			Hurt();

		if ( _ticksLeft <= 0 )
			Destroy();
	}

	protected override void OnDisabled()
	{
		if ( _flames.IsValid() )
			_flames.Destroy();
	}

	GameObject SpawnFlames( GameObject prefab, float hue )
	{
		if ( !prefab.IsValid() ) return null;

		var flames = prefab.Clone( new CloneConfig { Parent = GameObject, Transform = global::Transform.Zero, StartEnabled = false } );
		flames.Flags |= GameObjectFlags.NotSaved;
		flames.NetworkMode = NetworkMode.Never;

		foreach ( var emitter in flames.GetComponentsInChildren<ParticleModelEmitter>( true ).ToArray() )
			emitter.Target = GameObject;

		SetColor( flames, hue );

		flames.Enabled = true;
		return flames;
	}

	/// <summary>
	/// Картинки нашего огня серые, поэтому цвет целиком задаётся здесь, а не смешивается с рыжим.
	/// </summary>
	static void SetColor( GameObject flames, float hue )
	{
		foreach ( var effect in flames.GetComponentsInChildren<ParticleEffect>( true ).ToArray() )
		{
			// Дым остаётся серым
			if ( effect.Gradient.ConstantA.ToHsv().Saturation < 0.01f ) continue;

			effect.Gradient = new ParticleGradient
			{
				Type = ParticleGradient.ValueType.Range,
				Evaluation = ParticleGradient.EvaluationType.Particle,
				ConstantA = FireColor( hue - HueSpread ),
				ConstantB = FireColor( hue + HueSpread )
			};
		}
	}

	static Color FireColor( float hue )
	{
		var color = PureColor( hue );

		// Синий глазу кажется темнее жёлтого, поэтому немного выравниваем яркость
		var even = MathF.Pow( Brightness( PureColor( NormalHue ) ) / Brightness( color ), 0.3f );
		return new Color( color.r * even, color.g * even, color.b * even, 1f );
	}

	static Color PureColor( float hue )
	{
		Color color = new ColorHsv( (hue + 360f) % 360f, Saturation, 1f );

		// Частицы считают цвет в линейном виде, без этого оттенки уплывают
		return new Color( MathF.Pow( color.r, 2.2f ), MathF.Pow( color.g, 2.2f ), MathF.Pow( color.b, 2.2f ), 1f );
	}

	static float Brightness( Color color ) => color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;

	void Hurt()
	{
		if ( _damage <= 0f ) return;

		var damage = new DamageInfo( _damage, _attacker, _weapon )
		{
			Origin = WorldPosition,
			Position = WorldPosition
		};
		damage.Tags.Add( "fire" );
		damage.Tags.Add( "burn" );

		GetComponent<Component.IDamageable>()?.OnDamage( damage );
	}
}
