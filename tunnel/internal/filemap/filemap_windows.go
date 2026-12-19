//go:build windows

package filemap

import (
	"io"
	"os"
)

// Map reads the whole file into memory. Windows has no portable read-only
// mmap in x/sys/unix, and the filter files are small enough to hold in RAM.
func Map(f *os.File, size int64) ([]byte, error) {
	data := make([]byte, size)
	n, err := f.ReadAt(data, 0)
	if err != nil && err != io.EOF {
		return nil, err
	}
	return data[:n], nil
}

// Unmap is a no-op on Windows; the garbage collector frees the buffer.
func Unmap(_ []byte) {}
