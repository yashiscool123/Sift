//go:build !windows

package tunnel

import "syscall"

// dupTunFd duplicates a TUN file descriptor and sets it non-blocking.
func dupTunFd(fd int) (int, error) {
	dupFd, err := syscall.Dup(fd)
	if err != nil {
		return 0, err
	}
	if err := syscall.SetNonblock(dupFd, true); err != nil {
		logf("Failed to set TUN fd %d non-blocking: %v", dupFd, err)
	}
	return dupFd, nil
}
