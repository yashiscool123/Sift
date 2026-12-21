package mitm

import (
	"crypto/rand"
	"encoding/binary"
	"net"
	"sync/atomic"
	"time"
)

// trafficShapingEnabled controls upstream write shaping for filtered flows.
// Enabled by default; tests can disable it for speed.
var trafficShapingEnabled atomic.Bool

func init() {
	trafficShapingEnabled.Store(true)
}

// SetTrafficShaping toggles chunked, jittered writes for MITM upstream flows.
func SetTrafficShaping(enabled bool) {
	trafficShapingEnabled.Store(enabled)
}

// shapingConn splits writes into smaller random-sized chunks with a small
// random delay so TLS/HTTP traffic does not expose a constant write pattern.
type shapingConn struct {
	net.Conn
}

func newShapingConn(c net.Conn) net.Conn {
	if c == nil || !trafficShapingEnabled.Load() {
		return c
	}
	return &shapingConn{Conn: c}
}

func (s *shapingConn) Write(p []byte) (int, error) {
	if !trafficShapingEnabled.Load() || len(p) <= 512 {
		return s.Conn.Write(p)
	}
	written := 0
	for written < len(p) {
		chunk := 512 + randomInt(689) // 512..1200 bytes
		if chunk > len(p)-written {
			chunk = len(p) - written
		}
		n, err := s.Conn.Write(p[written : written+chunk])
		written += n
		if err != nil {
			return written, err
		}
		if written < len(p) {
			time.Sleep(time.Duration(randomInt(2500)) * time.Microsecond)
		}
	}
	return written, nil
}

func randomInt(max int) int {
	if max <= 1 {
		return 0
	}
	var b [4]byte
	if _, err := rand.Read(b[:]); err != nil {
		return 0
	}
	return int(binary.BigEndian.Uint32(b[:]) % uint32(max))
}
