using UnityEngine;

namespace Noryangjin.Network
{
    public class NetSessionRunner : MonoBehaviour
    {
        private static string _pendingReturn;
        private static string _pendingLeave;

        public static void RequestReturn(string message) => _pendingReturn = message;
        public static void RequestLeave(string message) => _pendingLeave = message;

        private void Update()
        {
            if (_pendingReturn != null)
            {
                string msg = _pendingReturn;
                _pendingReturn = null;
                NetSession.ReturnToMenu(msg);
            }
            else if (_pendingLeave != null)
            {
                NetSession.LastMessage = _pendingLeave;
                _pendingLeave = null;
                NetSession.Leave();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _pendingReturn = null;
            _pendingLeave = null;
        }
    }
}
