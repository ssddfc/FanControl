//  PawnIO module: MECHREVO P916F-PTL EC fan port access.
//  SPDX-License-Identifier: LGPL-2.1-or-later
//
//  Purpose: replace inpoutx64 for this project. It deliberately exposes only
//  the two EC ports used by the PM2 fan protocol (0x68 data, 0x6C command/status)
//  and nothing else. All handshake/timing/command logic stays in the calling
//  application (FanControl.Drivers.Ec.EcController), where it is unit tested.
//
//  Build (from PawnIO.Modules checkout):
//      pawncc MechrevoPTLEC.p -iinclude -C64 -;+ -(+ -p
//
//  The resulting .amx must be signed by the PawnIO maintainer before the
//  driver will load it. See docs/PAWNIO-MODULE.md in the FanControl repo.

#include <pawnio.inc>

const EC_DATA_PORT = 0x68;
const EC_COMMAND_PORT = 0x6C;

/// Only the two PM2 ports are reachable; no arbitrary I/O.
bool:is_allowed_port(port) {
    return port == EC_DATA_PORT || port == EC_COMMAND_PORT;
}

/// Read one byte from an allowed EC port.
///
/// @param in [0] = Port (0x68 or 0x6C)
/// @param in_size Must be 1
/// @param out [0] = Value
/// @param out_size Must be 1
/// @return An NTSTATUS
DEFINE_IOCTL_SIZED(ioctl_ec_inb, 1, 1) {
    new port = in[0] & 0xFFFF;

    if (!is_allowed_port(port))
        return STATUS_ACCESS_DENIED;

    out[0] = io_in_byte(port);
    return STATUS_SUCCESS;
}

/// Write one byte to an allowed EC port.
///
/// @param in [0] = Port (0x68 or 0x6C), [1] = Value
/// @param in_size Must be 2
/// @param out Unused
/// @param out_size Unused
/// @return An NTSTATUS
DEFINE_IOCTL_SIZED(ioctl_ec_outb, 2, 0) {
    new port = in[0] & 0xFFFF;
    new value = in[1] & 0xFF;

    if (!is_allowed_port(port))
        return STATUS_ACCESS_DENIED;

    io_out_byte(port, value);
    return STATUS_SUCCESS;
}

NTSTATUS:main() {
    if (get_arch() != ARCH_X64)
        return STATUS_NOT_SUPPORTED;

    return STATUS_SUCCESS;
}
