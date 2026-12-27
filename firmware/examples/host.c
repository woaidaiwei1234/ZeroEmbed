/* Loopback-only serial bridge simulator, one client at a time.
 * This carries raw UART bytes over TCP, NOT Modbus/TCP with an MBAP header. */
#ifndef _WIN32
#define _POSIX_C_SOURCE 200809L
#endif
#include "ze_node.h"
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
typedef SOCKET handle;
typedef int addr_len;
#define close_link closesocket
#define BAD_SOCKET INVALID_SOCKET
static uint32_t millis_now(void) { return (uint32_t)GetTickCount(); }
#else
#include <netinet/in.h>
#include <signal.h>
#include <sys/select.h>
#include <time.h>
#include <unistd.h>
typedef int handle;
typedef socklen_t addr_len;
#define close_link close
#define BAD_SOCKET (-1)
static uint32_t millis_now(void) {
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return (uint32_t)ts.tv_sec * 1000u + (uint32_t)(ts.tv_nsec / 1000000);
}
#endif

static int send_all(handle client, const uint8_t *data, size_t length) {
    while (length) {
        int n = (int)send(client, (const char *)data, (int)length, 0);
        if (n <= 0) return 0;
        data += n;
        length -= (size_t)n;
    }
    return 1;
}

static void serve(handle client) {
    ze_node node;
    uint8_t in[256], out[64];
    const uint32_t start = millis_now();
    uint32_t last_rx = start;
    ze_node_init(&node, start);
    for (;;) {
        struct timeval tv = {0, 5000};
        int activity;
        uint32_t now;
        int16_t values[3];
        double t;
        fd_set reads;
        FD_ZERO(&reads);
        FD_SET(client, &reads);
#ifdef _WIN32
        activity = select(0, &reads, NULL, NULL, &tv);
#else
        activity = select(client + 1, &reads, NULL, NULL, &tv);
#endif
        if (activity < 0) return;
        now = millis_now();
        if (node.received && (uint32_t)(now - last_rx) > 500u) ze_node_abort_frame(&node);
        if (activity) {
            int i, bytes = (int)recv(client, (char *)in, (int)sizeof in, 0);
            if (bytes <= 0) return;
            last_rx = now;
            for (i = 0; i < bytes; ++i) {
                size_t n = ze_node_feed(&node, in[i], out, sizeof out);
                if (!send_all(client, out, n)) return;
            }
        }
        t = (double)(now - start) * 0.001;
        values[0] = (int16_t)(62.0 + 23.0 * sin(t * 4.1) + 5.0 * sin(t * 8.2));
        values[1] = (int16_t)(45.0 + 19.0 * sin(t * 4.1 - 0.9));
        values[2] = (int16_t)(12.0 + 10.0 * fabs(sin(t * 2.05)));
        if (!send_all(client, out, ze_node_sample(&node, now, values, out, sizeof out))) return;
    }
}

int main(int argc, char **argv) {
    struct sockaddr_in addr = {0};
    addr_len len = (addr_len)sizeof addr;
    handle server;
    char *end = NULL;
    long port = argc > 1 ? strtol(argv[1], &end, 10) : 37121;
#ifdef _WIN32
    WSADATA data;
    if (WSAStartup(MAKEWORD(2, 2), &data)) return 1;
#else
    signal(SIGPIPE, SIG_IGN);
#endif
    if (argc > 2 || (argc > 1 && (!*argv[1] || *end)) || port < 0 || port > 65535) {
        fprintf(stderr, "Usage: ZeroNode [port 0..65535]\n");
        return 2;
    }
    server = socket(AF_INET, SOCK_STREAM, 0);
    if (server == BAD_SOCKET) return 1;
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
    if (bind(server, (struct sockaddr *)&addr, len) || listen(server, 1) ||
        getsockname(server, (struct sockaddr *)&addr, &len)) {
        fprintf(stderr, "Cannot listen on local port %ld. Try a different port.\n", port);
        close_link(server);
        return 1;
    }
    printf("ZeroNode 127.0.0.1:%u\n", (unsigned)ntohs(addr.sin_port));
    puts("Raw stream | PING, INFO, RATE 10..5000, STOP, START | Ctrl+C to quit");
    fflush(stdout);
    for (;;) {
        handle client = accept(server, NULL, NULL);
        if (client == BAD_SOCKET) break;
        serve(client);
        close_link(client);
    }
    close_link(server);
#ifdef _WIN32
    WSACleanup();
#endif
    return 0;
}
