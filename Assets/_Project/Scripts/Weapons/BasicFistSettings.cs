using System;
using UnityEngine;

/// <summary>
/// Area of the punch that closes the basic combo. Authored on <see cref="WeaponScript"/> and only read by the Manopla.
/// The other punches keep the weapon's box, and damage and cadence are never decided here.
/// </summary>
[Serializable]
public sealed class BasicFistSettings
{
    [Tooltip("Liga a área redonda do terceiro golpe. Desligado, ele usa a caixa dos outros.")]
    public bool enabled;
    [Tooltip("Raio do terceiro golpe, em metros.")]
    [Min(.1f)] public float finalRadius = 1.6f;
    [Tooltip("Centro dele à frente de Dante, em metros. Em 1,2 o círculo cobre toda a caixa dos outros golpes.")]
    [Min(0f)] public float finalAhead = 1.2f;
    [Tooltip("Desenha no chão a caixa antiga dos golpes básicos.")]
    public bool showArea = true;
}
