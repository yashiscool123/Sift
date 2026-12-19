//go:build windows

package filemap

import (
	"fmt"
	"io"
	"os"
)

// MapRegion reads a range of a file handle into memory on Windows.
func MapRegion(fd int, offset, length int64) ([]byte, func(), error) {
	if length <= 0 {
		return nil, func() {}, nil
	}
	f := os.NewFile(uintptr(fd), "filemap-region")
	if f == nil {
		return nil, nil, fmt.Errorf("map region: invalid handle %d", fd)
	}
	defer f.Close()

	data := make([]byte, length)
	n, err := f.ReadAt(data, offset)
	if err != nil && err != io.EOF {
		return nil, nil, fmt.Errorf("read region fd %d offset %d len %d failed: %w", fd, offset, length, err)
	}
	return data[:n], func() {}, nil
}
