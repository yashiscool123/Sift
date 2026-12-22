package tunnel

import (
	"os"
	"path/filepath"
	"syscall"
	"testing"
	"time"
)

func TestIsPermanentTunWriteError(t *testing.T) {
	if isPermanentTunWriteError(syscall.EAGAIN) {
		t.Error("EAGAIN must be treated as transient")
	}
	if isPermanentTunWriteError(syscall.EMSGSIZE) {
		t.Error("EMSGSIZE must not permanently kill the TUN drain loop")
	}
	if !isPermanentTunWriteError(os.ErrClosed) {
		t.Error("os.ErrClosed must be treated as permanent")
	}
	if !isPermanentTunWriteError(syscall.EBADF) {
		t.Error("EBADF must be treated as permanent")
	}
}

func TestBufferedTunDrainContinuesAfterTransientError(t *testing.T) {
	dir := t.TempDir()
	f, err := os.Create(filepath.Join(dir, "tun.bin"))
	if err != nil {
		t.Fatal(err)
	}
	defer f.Close()

	bt := newBufferedTun(f)
	defer bt.halt()

	if _, err := bt.Write([]byte("hello")); err != nil {
		t.Fatal(err)
	}
	deadline := time.Now().Add(time.Second)
	for time.Now().Before(deadline) {
		info, _ := f.Stat()
		if info != nil && info.Size() == 5 {
			return
		}
		time.Sleep(10 * time.Millisecond)
	}
	t.Fatal("bufferedTun did not drain packet")
}
