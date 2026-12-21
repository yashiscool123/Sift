package tunnel

import "encoding/binary"

// Local service-discovery protocols broadcast the device name and identifiers
// on the local network. When local-discovery blocking is enabled, these ports
// are dropped so mDNS, LLMNR, NetBIOS name service and SSDP announcements do
// not leave the device:
//   - 5353/UDP: mDNS (224.0.0.251, ff02::fb)
//   - 5355/UDP: LLMNR (224.0.0.252, ff02::1:3)
//   - 137/UDP:  NetBIOS Name Service
//   - 1900/UDP: SSDP (239.255.255.250, ff02::c)
func isLocalDiscoveryPort(port int) bool {
	switch port {
	case 137, 1900, 5353, 5355:
		return true
	default:
		return false
	}
}

// isLocalDiscoveryPacket reports whether the packet is a UDP datagram to a
// local-discovery port. It uses the same lightweight IP-header parsing as the
// DNS/QUIC packet checks so the legacy Router path can drop these packets too.
func isLocalDiscoveryPacket(packet []byte, length int) bool {
	if length < ipv4HeaderSize+udpHeaderSize {
		return false
	}
	switch packet[0] >> 4 {
	case 4:
		if packet[9] != 17 {
			return false
		}
		ihl := int(packet[0]&0x0F) * 4
		if ihl+udpHeaderSize > length {
			return false
		}
		destPort := binary.BigEndian.Uint16(packet[ihl+2 : ihl+4])
		return isLocalDiscoveryPort(int(destPort))
	case 6:
		if length < ipv6HeaderSize+udpHeaderSize {
			return false
		}
		if packet[6] != 17 {
			return false
		}
		destPort := binary.BigEndian.Uint16(packet[ipv6HeaderSize+2 : ipv6HeaderSize+4])
		return isLocalDiscoveryPort(int(destPort))
	default:
		return false
	}
}
