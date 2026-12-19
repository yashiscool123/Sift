//go:build !windows

package filemap

import (
	"fmt"
	"os"

	"golang.org/x/sys/unix"
)

// MapRegion maps a range of a file descriptor read-only, aligning the offset to
// the OS page size (4 KB, or 16 KB on Android 15). The returned cleanup must be
// called when done.
func MapRegion(fd int, offset, length int64) ([]byte, func(), error) {
	if length <= 0 {
		return nil, func() {}, nil
	}
	pageSize := int64(os.Getpagesize())
	alignedOffset := (offset / pageSize) * pageSize
	diff := offset - alignedOffset
	alignedLength := length + diff

	data, err := unix.Mmap(fd, alignedOffset, int(alignedLength), unix.PROT_READ, unix.MAP_SHARED)
	if err != nil {
		return nil, nil, fmt.Errorf("mmap fd %d offset %d len %d failed: %w", fd, offset, length, err)
	}
	cleanup := func() {
		_ = unix.Munmap(data)
	}
	return data[diff : diff+length], cleanup, nil
}
