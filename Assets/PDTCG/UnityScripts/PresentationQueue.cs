using System;
using System.Collections;
using System.Collections.Generic;
using DigiCore;
using UnityEngine;

/// <summary>
/// 룰 엔진이 내보낸 GameEvent를 순서대로 연출로 재생한다.
/// 연출 중에는 IsPlaying == true → 입력 잠금. Skip 시 남은 이벤트를 즉시 최종 상태로 처리.
/// </summary>
public class PresentationQueue : MonoBehaviour
{
    public bool IsPlaying { get; private set; }
    public event Action OnIdle;

    readonly Queue<GameEvent> queue = new Queue<GameEvent>();
    readonly Dictionary<GameEventType, Func<GameEvent, IEnumerator>> handlers = new Dictionary<GameEventType, Func<GameEvent, IEnumerator>>();

    public void Register(GameEventType type, Func<GameEvent, IEnumerator> handler) { handlers[type] = handler; }

    public void Enqueue(IEnumerable<GameEvent> events)
    {
        foreach (var e in events) queue.Enqueue(e);
        if (!IsPlaying) StartCoroutine(Run());
    }

    public void SkipAll() { Anim.Skip = true; }

    IEnumerator Run()
    {
        IsPlaying = true;
        while (queue.Count > 0)
        {
            var e = queue.Dequeue();
            Func<GameEvent, IEnumerator> h;
            if (handlers.TryGetValue(e.Type, out h)) yield return StartCoroutine(h(e));
        }
        Anim.Skip = false;
        IsPlaying = false;
        if (OnIdle != null) OnIdle();
    }
}
