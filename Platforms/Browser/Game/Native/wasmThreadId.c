#include <pthread.h>
#include <stdint.h>

uint32_t __wrap_SystemNative_TryGetUInt32OSThreadId(void) {
    return (uint32_t)(uintptr_t)pthread_self();
}
