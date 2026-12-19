using System.Runtime.InteropServices;
using Sift.Core.SystemIntegration;

namespace Sift.Service;

/// <summary>Minimal Windows Service host using advapi32 service control APIs.</summary>
public static class NativeServiceHost
{
    private const uint ServiceWin32OwnProcess = 0x10;
    private const uint ServiceStartPending = 2;
    private const uint ServiceStopPending = 3;
    private const uint ServiceRunning = 4;
    private const uint ServiceStopped = 1;
    private const uint ServiceAcceptStop = 0x1;
    private const uint ServiceAcceptShutdown = 0x4;
    private const uint ServiceAcceptInterrogate = 0x80;
    private const uint ControlStop = 1;
    private const uint ControlInterrogate = 4;
    private const uint ControlShutdown = 5;

    private delegate void ServiceMainDelegate(int argc, IntPtr argv);
    private delegate uint HandlerExDelegate(uint control, uint eventType, IntPtr eventData, IntPtr context);

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceTableEntry
    {
        public IntPtr ServiceName;
        public IntPtr ServiceProc;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr RegisterServiceCtrlHandlerEx(string serviceName, HandlerExDelegate handler, IntPtr context);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetServiceStatus(IntPtr handle, ref ServiceStatus status);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool StartServiceCtrlDispatcher(IntPtr table);

    private static ServiceMainDelegate? _mainDelegate;
    private static HandlerExDelegate? _handlerDelegate;
    private static IntPtr _statusHandle;
    private static ServiceWorker? _worker;

    public static void Run()
    {
        _mainDelegate = ServiceMain;
        _handlerDelegate = HandlerEx;
        var namePtr = Marshal.StringToHGlobalUni(MachinePaths.ServiceName);
        var procPtr = Marshal.GetFunctionPointerForDelegate(_mainDelegate);
        var table = Marshal.AllocHGlobal(Marshal.SizeOf<ServiceTableEntry>() * 2);
        try
        {
            var entries = new[]
            {
                new ServiceTableEntry { ServiceName = namePtr, ServiceProc = procPtr },
                new ServiceTableEntry { ServiceName = IntPtr.Zero, ServiceProc = IntPtr.Zero },
            };
            for (var i = 0; i < entries.Length; i++)
                Marshal.StructureToPtr(entries[i], table + i * Marshal.SizeOf<ServiceTableEntry>(), false);
            StartServiceCtrlDispatcher(table);
        }
        finally
        {
            Marshal.FreeHGlobal(table);
            Marshal.FreeHGlobal(namePtr);
        }
    }

    private static void ServiceMain(int argc, IntPtr argv)
    {
        _statusHandle = RegisterServiceCtrlHandlerEx(MachinePaths.ServiceName, _handlerDelegate!, IntPtr.Zero);
        if (_statusHandle == IntPtr.Zero) return;
        Report(ServiceStartPending, 0);
        try
        {
            _worker = new ServiceWorker();
            if (!_worker.Start())
            {
                Report(ServiceStopped, 0);
                return;
            }
            Report(ServiceRunning, 0);
            _worker.Completion.Wait();
        }
        catch (Exception)
        {
            // The worker writes the error to the status file.
        }
        finally
        {
            Report(ServiceStopped, 0);
        }
    }

    private static uint HandlerEx(uint control, uint eventType, IntPtr eventData, IntPtr context)
    {
        switch (control)
        {
            case ControlStop:
                Report(ServiceStopPending, 0);
                _worker?.RequestStop(restoreDns: true);
                break;
            case ControlShutdown:
                _worker?.RequestStop(restoreDns: false);
                break;
            case ControlInterrogate:
                Report(_worker is { IsRunning: true } ? ServiceRunning : ServiceStopPending, 0);
                break;
        }
        return 0;
    }

    private static void Report(uint state, uint waitHint)
    {
        var status = new ServiceStatus
        {
            ServiceType = ServiceWin32OwnProcess,
            CurrentState = state,
            ControlsAccepted = state == ServiceRunning ? ServiceAcceptStop | ServiceAcceptShutdown | ServiceAcceptInterrogate : 0,
            Win32ExitCode = 0,
            ServiceSpecificExitCode = 0,
            CheckPoint = 0,
            WaitHint = waitHint,
        };
        SetServiceStatus(_statusHandle, ref status);
    }
}
