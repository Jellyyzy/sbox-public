/// <summary>
/// Фортиссимо: пять обычных выстрелов, шестым идёт залп. В залпе шесть обычных пуль летят веером,
/// а седьмая точно в прицел: она бьёт отдельным уроном, поджигает и отбрасывает.
/// </summary>
[Title( "Fortissimo" ), Category( "Weapon Pack" ), Icon( "music_note" )]
public sealed class FortissimoWeapon : PackWeapon
{
	const int NormalShots = 5;
	const int VolleyBullets = 6;

	// Залп тратит один патрон, поэтому круг занимает шесть
	const int CycleShots = NormalShots + 1;

	/// <summary>Насколько веер залпа шире обычного разброса, градусы.</summary>
	[Property] public float VolleySpread { get; set; } = 2.5f;

	/// <summary>Урон седьмой пули залпа. Остальные шесть бьют как обычный выстрел.</summary>
	[Property] public float FinalDamage { get; set; } = 40f;

	/// <summary>Скорость, с которой отлетает цель.</summary>
	[Property] public float FinalPush { get; set; } = 300f;

	/// <summary>Урон от огня в секунду.</summary>
	[Property] public float BurnDamage { get; set; } = 10f;

	[Property] public float BurnTime { get; set; } = 4f;

	/// <summary>Цвет огня по цветовому кругу, от 0 до 360. При 30 огонь обычный.</summary>
	[Property] public float FireHue { get; set; } = FireVictim.NormalHue;

	/// <summary>Как выглядит огонь на цели.</summary>
	[Property] public GameObject FirePrefab { get; set; }

	// Сколько обычных выстрелов уже сделано в этом круге. Знает только тот, кто стреляет.
	int _shots;
	bool _reloaded;

	protected override void OnReloadFinished()
	{
		base.OnReloadFinished();
		_reloaded = true;
	}

	public override void PrimaryAttack()
	{
		// С полным магазином круг начинается сначала. Прерванная перезарядка его не сбивает.
		if ( _reloaded && Clip1 >= PrimaryClipSize )
			_shots = 0;
		_reloaded = false;

		if ( _shots < NormalShots )
		{
			_shots++;
			base.PrimaryAttack();
			return;
		}

		if ( IsHeld && !TakePrimaryAmmo() ) return;

		_shots = 0;
		FireVolley();
		DoRecoil();
	}

	void FireVolley()
	{
		var config = Ballistics;
		var aim = CurrentSpread;
		var fan = aim + new Vector2( VolleySpread, VolleySpread ) * SpreadScale;

		var hits = ShootBullets( VolleyBullets, fan, config.Range, config.Radius, config.Damage, config.Force ).ToList();
		var final = ShootBullets( 1, aim, config.Range, config.Radius, FinalDamage, config.Force )[0];
		hits.Add( final );

		TimeSinceShoot = 0;

		// Звук и вспышка одни на весь залп, а трассер и след от пули у каждой свои
		var effects = new ShotEffect[hits.Count];
		for ( var i = 0; i < hits.Count; i++ )
			effects[i] = new ShotEffect( hits[i].EndPosition, hits[i].Hit, hits[i].Normal, hits[i].GameObject, hits[i].Surface, NoEvents: i > 0 );

		ShootEffects( effects );

		if ( final.Hit && GetEnemy( final.GameObject ).IsValid() )
			HitWithFinal( final.GameObject, final.Direction );
	}

	/// <summary>
	/// Стрелок сообщает хосту, в кого попала седьмая пуля. Сам урон пули к этому моменту уже отправлен.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void HitWithFinal( GameObject target, Vector3 direction )
	{
		var enemy = GetEnemy( target );
		if ( !enemy.IsValid() || !IsReachable( enemy.WorldPosition ) ) return;
		if ( direction.IsNaN || direction.IsInfinity ) return;

		// Когда на сервере выключен урон между игроками, не поджигаем их и не толкаем
		var attacker = GetAttacker();
		var isPlayer = enemy.GetComponent<PlayerController>().IsValid();
		if ( isPlayer && !ServerSettings.AllowPvp && attacker.IsValid() && attacker.GetComponent<PlayerController>().IsValid() ) return;

		// Немного вверх, иначе трение о пол сразу остановит
		var push = (direction.WithZ( 0 ).Normal + Vector3.Up * 0.5f).Normal * FinalPush;
		ApplyFinal( enemy, push, BurnDamage, BurnTime, attacker );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ApplyFinal( GameObject enemy, Vector3 push, float burnDamage, float burnTime, GameObject attacker )
	{
		if ( !enemy.IsValid() ) return;

		enemy.GetOrAddComponent<FireVictim>().Ignite( FirePrefab, burnDamage, burnTime, FireHue, attacker, GameObject );

		if ( push.Length < 1f ) return;

		// Игрока двигает его собственный компьютер, а NPC двигает хост
		var player = enemy.GetComponent<PlayerController>();
		if ( player.IsValid() && !player.IsProxy && player.Body.IsValid() )
		{
			player.PreventGrounding( 0.3f );
			player.Body.Velocity += push;
		}

		var npc = enemy.GetComponent<BaseNpc>();
		if ( npc.IsValid() && Networking.IsHost && !npc.IsSeated )
			npc.Launch( push );
	}

	/// <summary>
	/// Игрок или NPC, которому принадлежит задетая часть тела. Предметы не горят и не считаются врагами.
	/// </summary>
	static GameObject GetEnemy( GameObject hit )
	{
		if ( !hit.IsValid() ) return null;

		var player = hit.GetComponentInParent<PlayerController>();
		if ( player.IsValid() ) return player.GameObject;

		var npc = hit.GetComponentInParent<BaseNpc>();
		return npc.IsValid() ? npc.GameObject : null;
	}

	protected override List<PackTunable> GetTunables()
	{
		var list = base.GetTunables();

		foreach ( var tunable in list )
		{
			if ( tunable.Id == "damage" )
				tunable.Title = "Урон простого выстрела";

			// В магазин помещаются только целые круги, чтобы он всегда заканчивался залпом
			if ( tunable.Id == "clip" )
			{
				tunable.Title = "Патронов в магазине (залп каждый шестой)";
				tunable.Min = CycleShots;
				tunable.Max = CycleShots * 10;
				tunable.Step = CycleShots;
			}
		}

		list.Insert( 1, new PackTunable( "range", "Стрельба", "Дальность", 100f, 5000f, 50f,
			() => Ballistics.Range, v => Ballistics = Ballistics with { Range = v } ) );

		list.Add( new PackTunable( "final.damage", "Финальный выстрел", "Урон седьмой пули", 0f, 300f, 1f, () => FinalDamage, v => FinalDamage = v ) );
		list.Add( new PackTunable( "final.spread", "Финальный выстрел", "Ширина веера, градусы", 0f, 15f, 0.25f, () => VolleySpread, v => VolleySpread = v ) );
		list.Add( new PackTunable( "final.push", "Финальный выстрел", "Сила отбрасывания", 0f, 1500f, 25f, () => FinalPush, v => FinalPush = v ) );
		list.Add( new PackTunable( "burn.damage", "Поджог", "Урон в секунду", 0f, 100f, 1f, () => BurnDamage, v => BurnDamage = v ) );
		list.Add( new PackTunable( "burn.time", "Поджог", "Сколько горит, сек", 0.5f, 15f, 0.5f, () => BurnTime, v => BurnTime = v ) );
		list.Add( new PackTunable( "burn.hue", "Поджог", "Цвет огня (30 обычный, 120 зелёный, 240 синий)", 0f, 360f, 5f, () => FireHue, v => FireHue = v ) );

		return list;
	}
}
