"""Stand-in for the window in tests: relays the pipe of FAH to the test's socket (FAH_CASCA_SOQ)."""
import os, socket, sys, threading
s = socket.socket(socket.AF_UNIX); s.connect(os.environ["FAH_CASCA_SOQ"])
def ida():
    while b := s.recv(65536): sys.stdout.buffer.write(b); sys.stdout.buffer.flush()
threading.Thread(target=ida, daemon=True).start()
while b := os.read(0, 65536): s.sendall(b)
os._exit(0)
