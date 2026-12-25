/// <summary>
/// Одна механика оружия. Наследуйте от этого класса, добавьте компонент на префаб оружия рядом с PackWeapon,
/// и механика заработает. Один модуль подходит любому оружию пака.
/// Класс не abstract, потому что скрипты s&box такие классы не поддерживают. Сам по себе он ничего не делает.
/// </summary>
public class PackModule : Component
{
	/// <summary>
	/// Пуля во что-то попала. Вызывается только на хосте, по одному разу на каждую пулю или дробинку,
	/// поэтому здесь можно сразу наносить урон и создавать объекты.
	/// </summary>
	public virtual void OnBulletHit( PackWeapon weapon, Vector3 position, Vector3 normal, GameObject target ) { }

	/// <summary>
	/// Оружие выстрелило. Вызывается у каждого игрока по одному разу на выстрел, поэтому здесь место
	/// для эффектов, которые каждый рисует у себя сам. Урон и общие объекты делайте в OnBulletHit.
	/// </summary>
	public virtual void OnShot( PackWeapon weapon, Vector3 muzzle, Vector3 direction ) { }

	/// <summary>
	/// Числа этого модуля, для которых нужны ползунки в меню.
	/// </summary>
	public virtual List<PackTunable> GetTunables() => new();
}
