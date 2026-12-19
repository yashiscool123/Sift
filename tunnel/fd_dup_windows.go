//go:build windows

package tunnel

import "errors"

// dupTunFd is not available on Windows: the TUN entry points (Start, StartFull)
// are Android-only. Windows uses StartStandalone (loopback DNS).
func dupTunFd(_ int) (int, error) {
	return 0, errors.New("TUN file descriptors are not supported on Windows; use StartStandalone")
}
