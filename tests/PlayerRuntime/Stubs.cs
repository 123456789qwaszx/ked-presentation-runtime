using System;

// Unity 실행 없이 시간과 요청을 검사하는 데 필요한 경계만 둔다.
namespace UnityEngine
{
    public class Object { }
    public static class Time { public static int frameCount => 1; }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }
    public static class Debug
    {
        public static void LogException(Exception exception) => throw new Exception("트윈 콜백 오류", exception);
    }
}

// 그림을 고르는 일은 Unity의 StandRequestTests에서 확인한다.
public static class PortraitResolver
{
    public static string NormalizeEmotionCode(string input) => throw new NotSupportedException();
}
