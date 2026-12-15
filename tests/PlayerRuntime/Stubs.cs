using System;
using System.Collections;
using System.Collections.Generic;

// Unity 실행 없이 시간과 요청을 검사하는 데 필요한 경계만 둔다.
namespace UnityEngine
{
    public class Object { }
    // 중첩 열거자를 첫 프레임 대기까지 돈다. 시험이 직접 프레임을 넘긴다.
    public sealed class Coroutine
    {
        private readonly Stack<IEnumerator> _stack = new();
        public Coroutine(IEnumerator routine) => _stack.Push(routine);

        public bool Resume()
        {
            while (_stack.Count > 0)
            {
                IEnumerator top = _stack.Peek();
                if (!top.MoveNext())
                    _stack.Pop();
                else if (top.Current is IEnumerator nested)
                    _stack.Push(nested);
                else
                    return true;
            }
            return false;
        }
    }
    public class MonoBehaviour : Object
    {
        private readonly List<Coroutine> _routines = new();
        public Coroutine StartCoroutine(IEnumerator routine)
        {
            var coroutine = new Coroutine(routine);
            if (!coroutine.Resume()) return null;
            _routines.Add(coroutine);
            return coroutine;
        }
        public void StopCoroutine(Coroutine routine) => _routines.Remove(routine);
        public void StopCoroutine(IEnumerator routine) => throw new NotSupportedException();
        public void NextFrame()
        {
            foreach (Coroutine coroutine in _routines.ToArray())
                if (!coroutine.Resume()) _routines.Remove(coroutine);
        }
    }

    public static class Time { public static int frameCount => 1; }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }
    public static class Debug
    {
        public static void LogWarning(string message) { }
        public static void LogError(string message) => throw new Exception(message);
        public static void LogException(Exception exception) => throw new Exception("재생 콜백 오류", exception);
    }
}

// 그림을 고르는 일은 Unity의 StandRequestTests에서 확인한다.
public static class PortraitResolver
{
    public static string NormalizeEmotionCode(string input) => throw new NotSupportedException();
}
