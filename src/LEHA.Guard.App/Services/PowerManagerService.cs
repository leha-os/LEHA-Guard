using LEHA.Guard.App.Native;
using LEHA.Guard.Core.Services;

namespace LEHA.Guard.App.Services;

public sealed class PowerManagerService : IDisposable
{
    private readonly StructuredLogger _logger;
    private IntPtr _powerRequest = IntPtr.Zero;
    private bool _displayRequested;
    private bool _systemRequested;

    public PowerManagerService(StructuredLogger logger)
    {
        _logger = logger;
    }

    public bool IsKeepAwakeActive => _systemRequested;

    public void AcquireKeepAwake(bool keepDisplayOn)
    {
        try
        {
            EnsurePowerRequest();
            if (_powerRequest != IntPtr.Zero)
            {
                PowerInterop.PowerSetRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestSystemRequired);
                PowerInterop.PowerSetRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestExecutionRequired);
                _systemRequested = true;

                if (keepDisplayOn)
                {
                    PowerInterop.PowerSetRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
                    _displayRequested = true;
                }
                else if (_displayRequested)
                {
                    PowerInterop.PowerClearRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
                    _displayRequested = false;
                }
            }

            uint flags = PowerInterop.ES_CONTINUOUS | PowerInterop.ES_SYSTEM_REQUIRED;
            if (keepDisplayOn) flags |= PowerInterop.ES_DISPLAY_REQUIRED;
            PowerInterop.SetThreadExecutionState(flags);
            _logger.Info("PowerManager", "Keep-awake power request acquired.", new { keepDisplayOn });
        }
        catch (Exception ex)
        {
            _logger.Error("PowerManager", "Failed to acquire power request.", ex);
        }
    }

    public void ReleaseKeepAwake()
    {
        try
        {
            if (_powerRequest != IntPtr.Zero)
            {
                if (_displayRequested)
                {
                    PowerInterop.PowerClearRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
                    _displayRequested = false;
                }
                if (_systemRequested)
                {
                    PowerInterop.PowerClearRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestSystemRequired);
                    PowerInterop.PowerClearRequest(_powerRequest, PowerInterop.POWER_REQUEST_TYPE.PowerRequestExecutionRequired);
                    _systemRequested = false;
                }
            }
            PowerInterop.SetThreadExecutionState(PowerInterop.ES_CONTINUOUS);
            _logger.Info("PowerManager", "Keep-awake power request released.");
        }
        catch (Exception ex)
        {
            _logger.Error("PowerManager", "Failed to release power request.", ex);
        }
    }

    public void TurnDisplayOff(IntPtr windowHandle)
    {
        try
        {
            PowerInterop.SendMessage(windowHandle, PowerInterop.WM_SYSCOMMAND, (IntPtr)PowerInterop.SC_MONITORPOWER, (IntPtr)PowerInterop.MONITOR_OFF);
            _logger.Info("PowerManager", "Display powered off while keeping system active.");
        }
        catch (Exception ex)
        {
            _logger.Error("PowerManager", "Failed to power off display.", ex);
        }
    }

    public void DimDisplayLowPower(IntPtr windowHandle)
    {
        try
        {
            PowerInterop.SendMessage(windowHandle, PowerInterop.WM_SYSCOMMAND, (IntPtr)PowerInterop.SC_MONITORPOWER, (IntPtr)PowerInterop.MONITOR_LOWPOWER);
        }
        catch
        {
            // Ignore hardware display dimming failure
        }
    }

    private void EnsurePowerRequest()
    {
        if (_powerRequest != IntPtr.Zero) return;
        var ctx = new PowerInterop.REASON_CONTEXT
        {
            Version = PowerInterop.POWER_REQUEST_CONTEXT_VERSION,
            Flags = PowerInterop.POWER_REQUEST_CONTEXT_SIMPLE_STRING,
            SimpleReasonString = "LEHA Guard active workstation protection"
        };
        _powerRequest = PowerInterop.PowerCreateRequest(ref ctx);
    }

    public void Dispose()
    {
        ReleaseKeepAwake();
        if (_powerRequest != IntPtr.Zero)
        {
            PowerInterop.CloseHandle(_powerRequest);
            _powerRequest = IntPtr.Zero;
        }
    }
}
