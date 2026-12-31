"""Makes the battle clips: short videos drawn by render.html on the graphics card. See README.md."""

import argparse
import http.server
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import urllib.parse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from typing import NamedTuple

import cv2
import numpy as np

HERE = Path(__file__).resolve().parent
WIDTH, HEIGHT, FPS = 960, 540, 30
NO_SHOT = 500  # shot frame of a clip in which nothing is fired
STALL_SECONDS = 240  # without a new frame, the browser is started again; a busy or hot computer needs over a minute to start it
TRIES = 3

VEHICLES = {"m1a1": "M1A1", "t80": "T-80", "m60a3": "M60A3", "t62": "T-62", "m247": "M247", "zsu23": "ZSU-23",
            "m151": "M151", "brdm2": "BRDM-2", "ustruck": "US supply truck", "redtruck": "Red supply truck"}
WEAPONS = {"mg": "Machine gun", "tow": "TOW", "hellfire": "Hellfire", "rpg": "RPG", "bomb": "Bomb"}
MANEUVERS = {"moves": "Move", "adjusts": "Adjust", "hides": "Hide", "turns": "Turn", "smoke": "Smoke", "looks": "Look"}
SCENES = ("forest", "desert", "mountains", "shoal", "bridge", "city", "airport")
MISSILE_CARRIERS = ("m151", "brdm2")
RESULTS = {"missed": "missed", "hit": "hit, survives", "survives": "hit, survives", "destroyed": "destroyed"}


class Clip(NamedTuple):
    """One line of clips.txt."""

    name: str
    query: str
    frames: int
    shot: int


def read_list(path):
    """Reads clips.txt: name|query|frames|shot frame. Lines that start with # are comments."""
    clips = []
    for line in Path(path).read_text(encoding="utf-8").splitlines():
        if line.strip() and not line.startswith("#"):
            name, query, frames, shot = line.strip().split("|")
            clips.append(Clip(name, query, int(frames), int(shot)))
    names = [c.name for c in clips]
    double = sorted({n for n in names if names.count(n) > 1})
    if double:
        sys.exit(f"twice in the list: {', '.join(double)}")
    return clips


def choose(clips, wanted):
    """Picks clips by name. A name may use * for any text."""
    if not wanted:
        return clips
    chosen = []
    for w in wanted:
        pattern = re.compile(re.escape(w).replace(r"\*", ".*"))
        found = [c for c in clips if pattern.fullmatch(c.name)]
        if not found:
            sys.exit(f"no clip is called {w}")
        chosen += [c for c in found if c not in chosen]
    return chosen


# ---------------------------------------------------------------- drawing


def find_browser():
    """Edge or Chrome. CLIP_BROWSER overrides the search."""
    named = os.environ.get("CLIP_BROWSER")
    if named:
        return named
    roots = [os.environ.get(v) for v in ("ProgramFiles(x86)", "ProgramFiles", "LOCALAPPDATA")]
    for root in filter(None, roots):
        for part in ("Microsoft/Edge/Application/msedge.exe", "Google/Chrome/Application/chrome.exe"):
            if (Path(root) / part).exists():
                return str(Path(root) / part)
    for name in ("microsoft-edge", "google-chrome", "chromium"):
        if shutil.which(name):
            return shutil.which(name)
    sys.exit("no Edge or Chrome found; set CLIP_BROWSER to its full path")


def develop(raw, frame, width, height, shot):
    """Turns the light values of one frame into a picture: glow, exposure, tone curve, grain, sharpening."""
    a = np.frombuffer(raw, np.float32).reshape(height, width, 4)
    a = np.minimum(a[..., :3] / np.maximum(a[..., 3:], 1), 60)
    scale = width / 960
    bright = np.maximum(a - 1.6, 0)
    small = cv2.resize(bright, (width // 8, height // 8), interpolation=cv2.INTER_AREA)
    wide = sum(w * cv2.GaussianBlur(small, (0, 0), r * scale / 8) for r, w in ((12, 0.07), (45, 0.06), (130, 0.05)))
    a = a + 0.10 * cv2.GaussianBlur(bright, (0, 0), 3 * scale) + cv2.resize(wide, (width, height), interpolation=cv2.INTER_CUBIC)

    # the camera shuts down a little when the flash hits it
    a = a * 0.62 * {0: 0.92, 1: 0.80, 2: 0.95}.get(frame - shot, 1)
    grey = (a @ np.array([0.2126, 0.7152, 0.0722], np.float32))[..., None]
    a = grey + (a - grey) * 1.06
    r = np.clip((a * (2.51 * a + 0.03)) / (a * (2.43 * a + 0.59) + 0.14), 0, 1) ** (1 / 2.2)

    corners = np.linspace(-1, 1, width)[None] ** 2 * 0.8 + np.linspace(-1, 1, height)[:, None] ** 2 * 0.5
    r = r * (1 - 0.16 * corners[..., None])
    grain = np.random.default_rng(frame).normal(0, 1, (height, width)).astype(np.float32)
    r = r + cv2.GaussianBlur(grain, (0, 0), 0.6)[..., None] * 0.013 * (1.1 - r)
    r = r + (r - cv2.GaussianBlur(r, (0, 0), 1.1)) * 0.35
    return (np.clip(r, 0, 1)[..., ::-1] * 255 + 0.5).astype(np.uint8)


class Studio:
    """A hidden browser that draws, and a server only this computer can reach, which takes its frames."""

    def __init__(self):
        self.browser_path = find_browser()
        self.work = Path(tempfile.mkdtemp(prefix="clips-"))
        self.pool = ThreadPoolExecutor(4)
        self.lock = threading.Lock()
        self.browser = None
        self.profile = None
        self.folder, self.shot = self.work, NO_SHOT
        self.tag, self.frames, self.errors, self.last = "", {}, [], 0.0
        studio = self

        class Handler(http.server.BaseHTTPRequestHandler):
            """Serves render.html and receives what it draws."""

            def reply(self, body=b""):
                self.send_response(200)
                self.send_header("Content-Type", "text/html; charset=utf-8")
                self.send_header("Cache-Control", "no-store")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

            def do_GET(self):
                is_page = self.path.startswith("/render.html?")
                self.reply((HERE / "render.html").read_bytes() if is_page else b"")

            def do_POST(self):
                body = self.rfile.read(int(self.headers["Content-Length"]))
                sent_from = urllib.parse.urlparse(self.headers.get("Referer", "")).query
                studio.receive(self.path, body, urllib.parse.parse_qs(sent_from).get("id", [""])[0])
                self.reply()

            def log_message(self, *args):
                """Keeps the console quiet."""

        class Server(http.server.ThreadingHTTPServer):
            """Does not mind that the browser is closed in the middle of a request."""

            def handle_error(self, request, client_address):
                if not isinstance(sys.exc_info()[1], ConnectionError):
                    super().handle_error(request, client_address)

        self.server = Server(("127.0.0.1", 0), Handler)  # DevSkim: ignore DS162092 - only this computer may reach it
        threading.Thread(target=self.server.serve_forever, daemon=True).start()

    def receive(self, path, body, tag):
        """Takes one frame or message. What an earlier, stopped page still sends is dropped."""
        with self.lock:
            if tag != self.tag:
                return
            m = re.fullmatch(r"/f(\d+)_(\d+)x(\d+)\.raw", path)
            if m:
                frame, width, height = map(int, m.groups())
                self.last = time.monotonic()
                self.frames[frame] = self.pool.submit(self.save, body, frame, width, height, self.folder, self.shot)
            elif path == "/log" and re.match(rb"ERR|GPU|LOST", body):
                self.errors.append(body.decode("utf-8", "replace"))

    @staticmethod
    def save(raw, frame, width, height, folder, shot):
        """Writes one frame as a picture."""
        if not cv2.imwrite(str(folder / f"{frame:03d}.png"), develop(raw, frame, width, height, shot)):
            raise OSError(f"cannot write frame {frame}")

    def draw(self, query, wanted, shot, folder):
        """Draws the wanted frames of one clip into the folder."""
        folder.mkdir(parents=True, exist_ok=True)
        for _ in range(TRIES):
            with self.lock:
                self.tag = str(time.time_ns())
                self.frames, self.errors, self.last = {}, [], time.monotonic()
                self.folder, self.shot = folder, shot
            self.open_page(f"{query}&id={self.tag}")
            # The page also says when it is done, but that message can get lost. Counting frames cannot fail.
            while not self.errors and time.monotonic() - self.last < STALL_SECONDS and not wanted <= set(self.frames):
                time.sleep(0.2)
            self.close_page()
            if self.errors:
                raise RuntimeError(self.errors[0])
            if wanted <= set(self.frames):
                for f in wanted:
                    self.frames[f].result()
                return
            print(f"  stopped after {len(self.frames)} of {len(wanted)} frames, trying again", flush=True)
        raise RuntimeError(f"no result after {TRIES} tries")

    def open_page(self, query):
        """Starts the browser on render.html."""
        self.profile = profile = tempfile.mkdtemp(prefix="profile-", dir=self.work)
        address = f"{self.server.server_address[0]}:{self.server.server_address[1]}"
        self.browser = subprocess.Popen(
            [
                self.browser_path,
                "--headless=new",
                f"--user-data-dir={profile}",
                "--no-first-run",
                "--disable-extensions",
                "--disable-renderer-priority-management",
                "--disable-background-timer-throttling",
                "--disable-renderer-backgrounding",
                "--disable-backgrounding-occluded-windows",
                "--force_high_performance_gpu",
                f"http://{address}/render.html?{query}",  # DevSkim: ignore DS137138 - never leaves this computer
            ],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )

    def close_page(self):
        """Ends the browser this studio started, with everything it started."""
        if self.browser is None:
            return
        browser, self.browser = self.browser, None
        for _ in range(TRIES):
            if os.name == "nt":
                subprocess.run(["taskkill", "/PID", str(browser.pid), "/T", "/F"], capture_output=True, check=False)
            else:
                browser.terminate()
            try:
                browser.wait(timeout=30)
                # About 60 MB for every clip: a long run would fill the disk if these stayed until the end.
                shutil.rmtree(self.profile, ignore_errors=True)
                return
            except subprocess.TimeoutExpired:
                pass
        # The next clip gets a browser of its own, so one that hangs must not end the whole run.
        print(f"  browser {browser.pid} does not close; going on without it", flush=True)

    def close(self):
        """Ends everything and removes the temporary files."""
        self.close_page()
        self.server.shutdown()
        self.pool.shutdown()
        shutil.rmtree(self.work, ignore_errors=True)


def encode(folder, frames, target):
    """Joins the pictures into a video, about 0.7 MB a clip."""
    part = target.with_suffix(".part.mp4")
    subprocess.run(
        ["ffmpeg", "-v", "error", "-y", "-threads", "3", "-framerate", str(FPS), "-i", str(folder / "%03d.png")]
        + ["-frames:v", str(frames), "-vf", "hqdn3d=2:2:5:5", "-pix_fmt", "yuv420p", "-c:v", "libx264"]
        + ["-crf", "28", "-preset", "veryslow", "-movflags", "+faststart", str(part)],
        check=True,
    )
    part.replace(target)


def make(clips, out, again):
    """Makes the clips that are not there yet. Returns False if one failed."""
    left = [c for c in clips if again or not (out / f"{c.name}.mp4").exists()]
    print(f"{len(clips)} clips, {len(left)} to make")
    failed = []
    studio = Studio()
    try:
        for i, c in enumerate(left, 1):
            start = time.monotonic()
            folder = studio.work / c.name
            try:
                studio.draw(f"{c.query}&n={c.frames}", set(range(c.frames)), c.shot, folder)
                encode(folder, c.frames, out / f"{c.name}.mp4")
                print(f"{i} of {len(left)}: {c.name}, {time.monotonic() - start:.0f} s", flush=True)
            except (RuntimeError, OSError, subprocess.SubprocessError) as e:
                failed.append(c.name)
                print(f"{i} of {len(left)}: {c.name} FAILED: {e}", flush=True)
            shutil.rmtree(folder, ignore_errors=True)
    finally:
        studio.close()
    if failed:
        print("failed:", ", ".join(failed))
    return not failed


def stills(clips, frames, target):
    """Draws a few frames of each clip, quickly and a little grainy, into one picture with a row per clip."""
    rows = []
    studio = Studio()
    try:
        for c in clips:
            numbers = [min(f, c.frames - 1) for f in frames]
            folder = studio.work / c.name
            query = f"{c.query}&n={max(numbers) + 1}&spp=3&f={','.join(map(str, numbers))}"
            studio.draw(query, set(numbers), c.shot, folder)
            row = [cv2.resize(cv2.imread(str(folder / f"{f:03d}.png")), (480, 270), interpolation=cv2.INTER_AREA) for f in numbers]
            for picture, f in zip(row, numbers):
                write(picture, f"{c.name} {f}", (8, 20), 0.5, 1)
            rows.append(np.hstack(row))
    finally:
        studio.close()
    cv2.imwrite(str(target), np.vstack(rows))
    print(target)


# ---------------------------------------------------------------- looking at finished clips


def read_video(path, size=None):
    """Reads all pictures of a clip."""
    video, pictures = cv2.VideoCapture(str(path)), []
    while True:
        ok, picture = video.read()
        if not ok:
            return pictures
        pictures.append(cv2.resize(picture, size, interpolation=cv2.INTER_AREA) if size else picture)


def write(picture, text, place, size, weight):
    """Writes white text on a picture."""
    cv2.putText(picture, text, place, cv2.FONT_HERSHEY_SIMPLEX, size, (255, 255, 255), weight, cv2.LINE_AA)


def problems(clip, out):
    """Lists what is wrong with a finished clip."""
    path = out / f"{clip.name}.mp4"
    if not path.exists():
        return ["missing"]
    pictures = [p.astype(np.int16) for p in read_video(path, (240, 135))]
    if len(pictures) != clip.frames:
        return [f"{len(pictures)} frames, not {clip.frames}"]
    found = []
    change = [np.abs(b - a).mean() for a, b in zip(pictures, pictures[1:])]
    if min(change[:-1]) < 0.002:
        found.append(f"frozen at {int(np.argmin(change[:-1]))}")
    if clip.shot != NO_SHOT and "mg" not in clip.name.split("-"):
        biggest = int(np.argmax(change)) + 1
        if not clip.shot - 2 <= biggest <= clip.shot + 16 and max(change) > 3:
            found.append(f"biggest change at {biggest}")
        if max(change[clip.shot - 2 : clip.shot + 1]) < 1.2:
            found.append(f"no shot at {clip.shot}")
    jumps = [i for i in range(60, len(change)) if change[i] > 6 * np.median(change[50:]) + 1.5]
    if jumps:
        found.append(f"jumps at {jumps[:5]}")
    if np.mean(pictures[-1]) < 25 or np.mean(pictures[0]) < 60:
        found.append("too dark")
    return found


def check(clips, out):
    """Checks finished clips. Returns False if one has a problem."""
    with ThreadPoolExecutor(5) as pool:
        results = list(zip(clips, pool.map(lambda c: problems(c, out), clips)))
    bad = [(c.name, p) for c, p in results if p]
    for name, p in bad:
        print(f"{name}: {'; '.join(p)}")
    print(f"{len(clips) - len(bad)} of {len(clips)} clips are good")
    return not bad


def caption(name):
    """What a clip shows, in words: m1a1-side-tow-missed-0 is 'M1A1 side: TOW, missed'."""
    scene, _, rest_of_name = name.partition("-")
    if scene in SCENES:
        return f"{scene.capitalize()}, {caption(rest_of_name)}"
    vehicle, view, *rest = name.split("-")
    vehicle, rest = VEHICLES[vehicle], rest[:-1]
    if rest[0] == "fires":
        weapon = "machine gun" if "mg" in rest else "missile" if name.startswith(MISSILE_CARRIERS) else "main gun"
        return f"{vehicle} fires {weapon}, {view}"
    if rest[0] in MANEUVERS:
        return f"{vehicle}: " + ", ".join([MANEUVERS[rest[0]]] + [RESULTS[r] for r in rest[1:]])
    return f"{vehicle} {view}: {WEAPONS.get(rest[0], 'Cannon')}, {RESULTS[rest[-1]]}"


def review(clips, out, target):
    """Joins finished clips into one video with captions."""
    missing = [c.name for c in clips if not (out / f"{c.name}.mp4").exists()]
    if missing:
        sys.exit(f"not made yet: {', '.join(missing)}")
    video = subprocess.Popen(
        ["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{WIDTH}x{HEIGHT}", "-r", str(FPS)]
        + ["-i", "-", "-c:v", "libx264", "-profile:v", "main", "-pix_fmt", "yuv420p", "-crf", "25", "-threads", "4"]
        + ["-tune", "fastdecode", "-bf", "0", "-g", "15", "-movflags", "+faststart", str(target)],
        stdin=subprocess.PIPE,
    )
    for c in clips:
        text = caption(c.name)
        width = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, 0.75, 2)[0][0]
        for picture in read_video(out / f"{c.name}.mp4"):
            box = picture[494:530, 12 : 36 + width]
            box[:] = (box * 0.4).astype(np.uint8)
            write(picture, text, (24, 520), 0.75, 2)
            video.stdin.write(picture.tobytes())
    video.stdin.close()
    if video.wait():
        sys.exit("ffmpeg failed")
    print(target)


def main():
    """Reads the command line."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--list", default=HERE / "clips.txt", help="the clip list (default: clips.txt)")
    parser.add_argument("--out", type=Path, default=HERE / "out", help="folder of the finished clips (default: out)")
    commands = parser.add_subparsers(dest="command", required=True)
    names_help = "clip names; * stands for any text, as in 'm1a1-*'"
    p = commands.add_parser("list", help="show the names")
    p.add_argument("names", nargs="*", help=names_help)
    p = commands.add_parser("make", help="make the clips that are missing")
    p.add_argument("names", nargs="*", help=names_help)
    p.add_argument("--again", action="store_true", help="also make those that are there")
    p = commands.add_parser("stills", help="quick test pictures: a few frames of each clip")
    p.add_argument("names", nargs="+", help=names_help)
    p.add_argument("--frames", default="5,20,30,50,75", help="which frames (default: 5,20,30,50,75)")
    p = commands.add_parser("check", help="look for missing, frozen, dark or broken clips")
    p.add_argument("names", nargs="*", help=names_help)
    p = commands.add_parser("review", help="join clips into review.mp4, with captions")
    p.add_argument("names", nargs="+", help=names_help)
    a = parser.parse_args()

    if os.name == "nt":  # stay out of the way of other work; what this starts inherits it
        import ctypes

        kernel = ctypes.windll.kernel32
        kernel.GetCurrentProcess.restype = ctypes.c_void_p
        kernel.SetPriorityClass(ctypes.c_void_p(kernel.GetCurrentProcess()), 0x4000)
    cv2.setNumThreads(1)
    clips = choose(read_list(a.list), a.names)
    a.out.mkdir(parents=True, exist_ok=True)
    good = True
    if a.command == "list":
        print("\n".join(c.name for c in clips))
    elif a.command == "make":
        good = make(clips, a.out, a.again)
    elif a.command == "stills":
        stills(clips, [int(f) for f in a.frames.split(",")], a.out / "stills.jpg")
    elif a.command == "check":
        good = check(clips, a.out)
    else:
        review(clips, a.out, a.out / "review.mp4")
    sys.exit(0 if good else 1)


if __name__ == "__main__":
    main()
