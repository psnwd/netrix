#pragma once

// Logging for the redirector.
//
// This DLL is loaded into a windowed process, so printf had no console to write to and every diagnostic
// (driver registration, handshake failures, NFAPI errors) was discarded. The app registers a callback and
// receives the lines instead; without a callback the messages go to the debugger output.

typedef void(__cdecl* RedirectorLogCallback)(int level, const char* message);

// level 0 = detail, 1 = warning, 2 = error
void SetLogCallback(RedirectorLogCallback callback);
void LogF(const char* format, ...);
void LogLine(const char* text);
