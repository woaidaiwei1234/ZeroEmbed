"""Exercise an actual local TCP link. Uses an ephemeral port and synthetic data."""
import queue
import socket
import subprocess
import sys
import threading
import unittest


class Loopback(unittest.TestCase):
    def test_two_sessions(self):
        with subprocess.Popen([sys.argv[1], '0'], stdout=subprocess.PIPE, text=True) as proc:
            try:
                ready = queue.Queue()
                threading.Thread(target=lambda: ready.put(proc.stdout.readline()), daemon=True).start()
                line = ready.get(timeout=5)
                self.assertTrue(line.startswith('ZeroNode 127.0.0.1:'), line)
                addr = ('127.0.0.1', int(line.split(':')[-1]))
                for _ in range(2):
                    with socket.create_connection(addr, timeout=3) as client, client.makefile('rb') as f:
                        values = [int(x) for x in f.readline().split(b',')]
                        self.assertEqual(len(values), 3)
                        self.assertTrue(all(0 <= v <= 100 for v in values))
                        client.sendall(b'STOP\r\n')
                        for _ in range(10):
                            if f.readline() == b'OK STOP\n':
                                break
                        else:
                            self.fail('no STOP acknowledgement')
                        client.sendall(b'PI')
                        client.sendall(b'NG\nINFO\nRATE 80\n')
                        self.assertEqual(f.readline(), b'PONG\n')
                        self.assertEqual(f.readline(), b'ZeroEmbed 1.0\n')
                        self.assertEqual(f.readline(), b'OK RATE\n')
                        # Registers 3 and 4 are period_ms and stream_enabled.
                        client.sendall(bytes.fromhex('01 03 00'))
                        client.sendall(bytes.fromhex('03 00 02 34 0B'))
                        self.assertEqual(f.read(9), bytes.fromhex('01 03 04 00 50 00 00 FA 22'))
                        client.sendall(b'START\n')
                        self.assertEqual(f.readline(), b'OK START\n')
                        self.assertEqual(len(f.readline().split(b',')), 3)
            finally:
                proc.terminate()
                proc.wait(timeout=3)


if __name__ == '__main__':
    unittest.main(argv=[sys.argv[0]])
