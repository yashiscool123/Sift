//go:build !windows

package filemap

import (
	"os"

	"golang.org/x/sys/unix"
)

// Map maps the whole file read-only.
func Map(f *os.File, size int64) ([]byte, error) {
	return unix.Mmap(int(f.Fd()), 0, int(size), unix.PROT_READ, unix.MAP_SHARED)
}

// Unmap releases a mapping created by Map.
func Unmap(data []byte) {
	_ = unix.Munmap(data)
}
