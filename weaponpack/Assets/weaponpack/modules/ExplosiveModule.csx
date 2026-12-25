/// <summary>
/// Каждая пуля взрывается там, куда попала.
/// </summary>
[Title( "Module: Explosive" ), Category( "Weapon Pack" ), Icon( "local_fire_department" )]
public sealed class ExplosiveModule : PackModule, Component.IDamageable.IEvents
{
	[Property] public float Radius { get; set; } = 150f;
	[Property] public float Damage { get; set; } = 50f;

	/// <summary>Насколько сильно взрыв раскидывает предметы.</summary>
	[Property] public float Force { get; set; } = 2f;

	/// <summary>Доля урона, которую получает сам стрелок. При нуле взрыв только подбрасывает.</summary>
	[Property] public float SelfDamage { get; set; } = 0.25f;

	// Стрелок, пока считается наш взрыв: урон от него приходит прямо внутри Explosion.Spawn
	GameObject _shooter;

	public override void OnBulletHit( PackWeapon weapon, Vector3 position, Vector3 normal, GameObject target )
	{
		var attacker = weapon.GetAttacker();

		_shooter = attacker;
		try
		{
			Explosion.Spawn( new ExplosionEvent
			{
				Source = weapon.GameObject,
				Attacker = attacker,
				// Чуть отступаем от поверхности, иначе стена заслонит всех от взрыва
				Position = position + normal * 4f,
				Rotation = Rotation.Identity,
				Radius = Radius,
				Damage = Damage,
				ForceScale = Force
			} );
		}
		finally
		{
			_shooter = null;
		}
	}

	public void OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( _shooter.IsValid() && e.Victim == _shooter )
			e.AcceptedDamage *= SelfDamage;
	}

	public override List<PackTunable> GetTunables()
	{
		return new List<PackTunable>
		{
			new( "explosive.radius", "Взрыв", "Радиус", 32f, 1000f, 1f, () => Radius, v => Radius = v ),
			new( "explosive.damage", "Взрыв", "Урон в центре", 0f, 500f, 1f, () => Damage, v => Damage = v ),
			new( "explosive.force", "Взрыв", "Сила разлёта", 0f, 20f, 0.25f, () => Force, v => Force = v ),
			new( "explosive.self", "Взрыв", "Урон себе (1 = полный)", 0f, 1f, 0.05f, () => SelfDamage, v => SelfDamage = v ),
		};
	}
}
