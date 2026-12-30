using System;
using System.IO;
using System.Text;
using System.Threading;

namespace ZhillyNative
{
    public enum AgentState
    {
        IDLE,
        ARMED,
        ACTING,
        RECOVERING,
        DONE,
        ABORTED
    }

    public sealed class AgentLogger
    {
        private readonly object _lock = new object();
        private readonly string _logPath;
        public Action<string> OnLine;

        public AgentLogger(string logPath = null)
        {
            _logPath = logPath;
            if (!string.IsNullOrEmpty(_logPath))
            {
                string dir = Path.GetDirectoryName(_logPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            }
        }

        public void Log(string category, string message)
        {
            string line = string.Format("[{0:HH:mm:ss.fff}] [{1}] {2}", DateTime.Now, category, message);
            lock (_lock)
            {
                if (!string.IsNullOrEmpty(_logPath))
                {
                    try { File.AppendAllText(_logPath, line + Environment.NewLine, Encoding.UTF8); } catch { }
                }
            }
            var cb = OnLine;
            if (cb != null) cb(line);
        }
    }

    public sealed class AgentStateMachine
    {
        private readonly object _lock = new object();
        private readonly AgentLogger _logger;
        private AgentState _state = AgentState.IDLE;
        private string _lastReason = "startup";
        private CancellationTokenSource _cts = new CancellationTokenSource();

        public event Action<AgentState, AgentState, string> OnStateChanged;

        public AgentStateMachine(AgentLogger logger)
        {
            _logger = logger;
        }

        public AgentState CurrentState
        {
            get { lock (_lock) return _state; }
        }

        public string LastReason
        {
            get { lock (_lock) return _lastReason; }
        }

        public CancellationToken CurrentToken
        {
            get { lock (_lock) return _cts.Token; }
        }

        public bool IsOverlayActiveState
        {
            get
            {
                var s = CurrentState;
                return s == AgentState.ACTING || s == AgentState.RECOVERING;
            }
        }

        public static bool IsValidTransition(AgentState from, AgentState to)
        {
            if (to == AgentState.ABORTED) return true;
            if (from == to) return true;
            switch (from)
            {
                case AgentState.IDLE:
                    return to == AgentState.ARMED || to == AgentState.ACTING;
                case AgentState.ARMED:
                    return to == AgentState.ACTING || to == AgentState.IDLE;
                case AgentState.ACTING:
                    return to == AgentState.RECOVERING || to == AgentState.DONE || to == AgentState.IDLE;
                case AgentState.RECOVERING:
                    return to == AgentState.ACTING || to == AgentState.DONE;
                case AgentState.DONE:
                case AgentState.ABORTED:
                    return to == AgentState.IDLE || to == AgentState.ARMED || to == AgentState.ACTING;
                default:
                    return false;
            }
        }

        public bool Transition(AgentState next, string reason)
        {
            AgentState prev;
            string r = string.IsNullOrEmpty(reason) ? "unspecified" : reason;
            lock (_lock)
            {
                prev = _state;
                if (!IsValidTransition(prev, next))
                {
                    _logger.Log("STATE_INVALID", string.Format("{0} -> {1} rejected (reason={2})", prev, next, r));
                    return false;
                }
                _state = next;
                _lastReason = r;

                if (next == AgentState.ACTING && _cts.IsCancellationRequested)
                {
                    _cts.Dispose();
                    _cts = new CancellationTokenSource();
                }
                else if (next == AgentState.ARMED)
                {
                    if (_cts.IsCancellationRequested)
                    {
                        _cts.Dispose();
                        _cts = new CancellationTokenSource();
                    }
                }
                else if (next == AgentState.ABORTED)
                {
                    try { _cts.Cancel(); } catch { }
                }
            }

            _logger.Log("STATE", string.Format("{0} -> {1} (reason={2})", prev, next, r));
            var handler = OnStateChanged;
            if (handler != null) handler(prev, next, r);
            return true;
        }

        public void CancelAndAbort(string reason)
        {
            Transition(AgentState.ABORTED, reason);
        }

        public void ResetToIdle(string reason)
        {
            lock (_lock)
            {
                if (_cts.IsCancellationRequested)
                {
                    _cts.Dispose();
                    _cts = new CancellationTokenSource();
                }
            }
            Transition(AgentState.IDLE, reason);
        }
    }
}
