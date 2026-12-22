// kr2 - ReXGlue Recompiled Project
//
// Mid-function hooks. ReXGlue's codegen reads the REX_MIDASM_AT lines in this file and inserts
// a call at each listed guest instruction.

#include "generated/default/kr2_funcs.h"

#include <rex/ppc/midasm.h>

#include <immintrin.h>

// ---------------------------------------------------------------------------------------------
// Spin-wait pause (issue #1, high CPU usage).
//
// The game waits for other threads in tight loops marked with the Xenon "db16cyc" hint, which
// asks the CPU to throttle the spinning thread. ReXGlue emits nothing for db16cyc, so those loops
// spin at full speed on the host. x86's PAUSE is the matching hint: it slows the spin, saves
// power, and frees the core's resources for its sibling hardware thread, without changing timing
// in any way the game can observe (the loop still re-checks its condition right away).
//
// The addresses are every db16cyc in default.xex (title 4B5607E3, the supported build), found
// in the generated code and each checked against the next code label.
// ---------------------------------------------------------------------------------------------
REX_MIDASM_HOOK(Kr2SpinPause, ()) { _mm_pause(); }

REX_MIDASM_AT(Kr2SpinPause, 0x823D2418, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D241C, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D2420, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D2424, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D2428, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D242C, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D2430, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D2434, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D9B08, before);
REX_MIDASM_AT(Kr2SpinPause, 0x823D9D24, before);
REX_MIDASM_AT(Kr2SpinPause, 0x824C7E4C, before);
REX_MIDASM_AT(Kr2SpinPause, 0x824C7EFC, before);
REX_MIDASM_AT(Kr2SpinPause, 0x824C8304, before);
REX_MIDASM_AT(Kr2SpinPause, 0x824C8388, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82603688, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82615834, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82645704, before);
REX_MIDASM_AT(Kr2SpinPause, 0x826460F0, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82648164, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82648C40, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82672C7C, before);
REX_MIDASM_AT(Kr2SpinPause, 0x82685428, before);
REX_MIDASM_AT(Kr2SpinPause, 0x8268C374, before);
REX_MIDASM_AT(Kr2SpinPause, 0x8268C3DC, before);
REX_MIDASM_AT(Kr2SpinPause, 0x8268DC50, before);
REX_MIDASM_AT(Kr2SpinPause, 0x8268DCE0, before);
