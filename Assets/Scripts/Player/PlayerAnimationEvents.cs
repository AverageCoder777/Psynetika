using System;
using UnityEngine;

public class PlayerAnimationEvents : MonoBehaviour
{
    // Событие окончания атаки (можно добавить и другие: OnHitFrame, OnFootstep и т.д.)
    public event Action AttackAnimationEnded;

    // Этот метод вызывается напрямую из Animation Event на клипе
    public void OnAttackAnimationEnd()
    {
        Debug.Log("Конец атаки инвокнут из визуала");
        AttackAnimationEnded?.Invoke();
    }
}