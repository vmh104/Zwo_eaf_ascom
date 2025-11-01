using ASCOM;                   // for DriverException, NotConnectedException, etc.
using ASCOM.DeviceInterface;  // IFocuserV3
using ASCOM.Utilities;        // Profile
using System;
using System.Collections;
using System.Runtime.InteropServices;

namespace ASCOM.ZWOEAF3
{
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    [Guid("C7E5E58B-7C5D-4F86-8E5A-8E3E0F8E5C31")] // replace with your own GUID if desired
    [ProgId("ASCOM.ZWOEAF3.Focuser")]
    public class Focuser : IFocuserV3, IDisposable
    {
        private const string EAF = "EAF_focuser.dll"; // <-- ZWO SDK DLL you copied

        // ZWO EAF SDK imports
        [DllImport(EAF)] private static extern int EAF_GetNum(ref int num);
        [DllImport(EAF)] private static extern int EAF_Open(int index, out IntPtr handle);
        [DllImport(EAF)] private static extern int EAF_Close(IntPtr handle);
        [DllImport(EAF)] private static extern int EAF_GetID(IntPtr handle, ref int id);
        [DllImport(EAF)] private static extern int EAF_GetPosition(IntPtr handle, ref int pos);
        [DllImport(EAF)] private static extern int EAF_Move(IntPtr handle, int pos);
        [DllImport(EAF)] private static extern int EAF_Stop(IntPtr handle);
        [DllImport(EAF)] private static extern int EAF_GetTemp(IntPtr handle, ref double tempC);
        [DllImport(EAF)] private static extern int EAF_GetProperty(IntPtr handle, ref int posMin, ref int posMax, ref int isReverse, ref int isAuto, ref int isTempComp);

        private const string ProfileSection = "Focuser";
        private const string DriverId = "ASCOM.ZWOEAF3.Focuser";
        private const string DriverDesc = "ZWO EAF (3)";
        private const string KeyDeviceId = "DeviceId";
        private const string KeyReverse  = "Reverse";

        private bool m_connected = false;
        private IntPtr m_handle = IntPtr.Zero;
        private int m_maxStep = 65535, m_minStep = 0, m_position = 0;
        private bool m_reverse = false;
        private int m_targetDeviceId = -1;

        [ComRegisterFunction]
        public static void RegisterASCOM(Type t) { using (var p = new Profile()) { p.DeviceType = ProfileSection; p.Register(DriverId, DriverDesc); } }

        [ComUnregisterFunction]
        public static void UnregisterASCOM(Type t) { using (var p = new Profile()) { p.DeviceType = ProfileSection; p.Unregister(DriverId); } }

        public Focuser()
        {
            using (var p = new Profile())
            {
                p.DeviceType = ProfileSection;
                if (int.TryParse(p.GetValue(DriverId, KeyDeviceId), out var id)) m_targetDeviceId = id;
                if (bool.TryParse(p.GetValue(DriverId, KeyReverse), out var rev)) m_reverse = rev;
            }
        }

        public void SetupDialog()
        {
            int n = 0; if (EAF_GetNum(ref n) != 0 || n <= 0) throw new DriverException("No EAF found.");
            if (m_targetDeviceId < 0)
            {
                if (EAF_Open(0, out var h) == 0)
                {
                    int id = 0; if (EAF_GetID(h, ref id) == 0) { m_targetDeviceId = id; SaveProfile(); }
                    EAF_Close(h);
                }
            }
        }

        public string DriverInfo => "ZWO EAF (3) – independent ASCOM driver via ZWO SDK";
        public string DriverVersion => "1.0.0.0";
        public string Description => DriverDesc;
        public string Name => DriverDesc;
        public short InterfaceVersion => 3;

        public bool Connected { get => m_connected; set { if (value != m_connected) { if (value) Connect(); else Disconnect(); } } }

        private void Connect()
        {
            int n = 0; if (EAF_GetNum(ref n) != 0 || n == 0) throw new DriverException("No EAF devices detected.");
            for (int i = 0; i < n; i++)
            {
                if (EAF_Open(i, out var h) == 0)
                {
                    int id = 0;
                    if (EAF_GetID(h, ref id) == 0)
                    {
                        if (m_targetDeviceId < 0) { m_targetDeviceId = id; SaveProfile(); }
                        if (id == m_targetDeviceId)
                        {
                            m_handle = h;
                            int isRev=0,isAuto=0,isTc=0;
                            EAF_GetProperty(m_handle, ref m_minStep, ref m_maxStep, ref isRev, ref isAuto, ref isTc);
                            EAF_GetPosition(m_handle, ref m_position);
                            m_connected = true; return;
                        }
                    }
                    EAF_Close(h);
                }
            }
            throw new DriverException($"EAF with DeviceId {m_targetDeviceId} not found. Run SetupDialog once with only the desired unit connected.");
        }

        private void Disconnect()
        {
            if (m_handle != IntPtr.Zero) { EAF_Close(m_handle); m_handle = IntPtr.Zero; }
            m_connected = false;
        }

        public bool IsMoving
        {
            get
            {
                if (m_handle == IntPtr.Zero) return false;
                int pos = 0;
                if (EAF_GetPosition(m_handle, ref pos) == 0) { bool moving = pos != m_position; m_position = pos; return moving; }
                return false;
            }
        }

        public void Halt() { if (m_handle == IntPtr.Zero) throw new NotConnectedException(); EAF_Stop(m_handle); }

        public void Move(int position)
        {
            if (m_handle == IntPtr.Zero) throw new NotConnectedException();
            int target = m_reverse ? (m_maxStep - position) : position;
            target = Math.Min(Math.Max(target, m_minStep), m_maxStep);
            int rc = EAF_Move(m_handle, target);
            if (rc != 0) throw new DriverException($"EAF_Move failed, rc={rc}");
        }

        public int Position
        {
            get
            {
                if (m_handle == IntPtr.Zero) throw new NotConnectedException();
                int pos = 0;
                if (EAF_GetPosition(m_handle, ref pos) == 0) { m_position = pos; return m_reverse ? (m_maxStep - pos) : pos; }
                throw new DriverException("EAF_GetPosition failed.");
            }
        }

        public bool Absolute => true;
        public int MaxStep => m_maxStep;
        public int MaxIncrement => m_maxStep;
        public double StepSize => 1.0;
        public bool TempComp { get => false; set { if (value) throw new PropertyNotImplementedException("TempComp", true); } }
        public bool TempCompAvailable => false;

        public double Temperature
        {
            get
            {
                if (m_handle == IntPtr.Zero) throw new NotConnectedException();
                double t = double.NaN;
                if (EAF_GetTemp(m_handle, ref t) == 0) return t;
                throw new PropertyNotImplementedException("Temperature", false);
            }
        }

        public void Dispose() { try { Disconnect(); } catch { } }

        private void SaveProfile()
        {
            using (var p = new Profile()) { p.DeviceType = "Focuser"; p.WriteValue(DriverId, KeyDeviceId, m_targetDeviceId.ToString()); p.WriteValue(DriverId, KeyReverse, m_reverse.ToString()); }
        }

        // ----- IAscomDevice members required by IFocuserV3 -----

        // No custom actions supported. Return empty list.
        public ArrayList SupportedActions => new ArrayList();

        // ASCOM "Action" extension point (none implemented here).
        public string Action(string actionName, string actionParameters)
        {
            // If you later add actions, handle them here by name.
            // For now, indicate that no actions are supported:
            throw new ASCOM.ActionNotImplementedException(actionName);
        }

        // Low-level command passthroughs (not used for EAF SDK version).
        public void CommandBlind(string command, bool raw)
        {
            throw new ASCOM.MethodNotImplementedException("CommandBlind");
        }

        public bool CommandBool(string command, bool raw)
        {
            throw new ASCOM.MethodNotImplementedException("CommandBool");
        }

        public string CommandString(string command, bool raw)
        {
            throw new ASCOM.MethodNotImplementedException("CommandString");
        }
        // Legacy Link shim required by some IFocuserV3 builds
        public bool Link
        {
            get => this.Connected;
            set => this.Connected = value;
        }
    }
}
