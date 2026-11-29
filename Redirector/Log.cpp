#include "Based.h"
#include "Log.h"

#include <cstdarg>
#include <cstdio>

namespace
{
	RedirectorLogCallback g_callback = nullptr;

	int LevelOf(const char* message)
	{
		if (strstr(message, "failed") || strstr(message, "Failed") || strstr(message, "error"))
		{
			return 1;
		}

		return 0;
	}
}

void SetLogCallback(RedirectorLogCallback callback)
{
	g_callback = callback;
}

void LogLine(const char* text)
{
	if (g_callback != nullptr)
	{
		g_callback(LevelOf(text), text);
		return;
	}

	OutputDebugStringA(text);
	OutputDebugStringA("\n");
}

void LogF(const char* format, ...)
{
	char buffer[1024];

	va_list args;
	va_start(args, format);
	vsnprintf(buffer, sizeof(buffer), format, args);
	va_end(args);

	// the call sites kept their trailing newline; the sink adds its own
	size_t length = strlen(buffer);
	while (length > 0 && (buffer[length - 1] == '\n' || buffer[length - 1] == '\r'))
	{
		buffer[--length] = '\0';
	}

	LogLine(buffer);
}
