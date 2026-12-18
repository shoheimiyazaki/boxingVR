"""Ask Qwen3.5-4B about a video (runs on tower32 in C:\\vlm\\venv).

usage: python watch.py VIDEO "QUESTION" [--fps 2] [--max-pixels 230400] [--start S --end S] [--tokens 800]
The model sees the frames as a video (time-aware), not as separate images.
"""
import argparse, sys, time
import av
import numpy as np
import torch
from transformers import AutoModelForImageTextToText, AutoProcessor

MODEL = r"C:\vlm\Qwen3.5-4B"

def main():
    p = argparse.ArgumentParser()
    p.add_argument("video"); p.add_argument("question", help="text, or @file with the question in UTF-8")
    p.add_argument("--fps", type=float, default=2.0)
    p.add_argument("--max-pixels", type=int, default=360 * 640)
    p.add_argument("--start", type=float); p.add_argument("--end", type=float)
    p.add_argument("--tokens", type=int, default=800)
    a = p.parse_args()
    if a.question.startswith("@"):
        a.question = open(a.question[1:], encoding="utf-8").read()
    t0 = time.time()
    model = AutoModelForImageTextToText.from_pretrained(MODEL, dtype=torch.bfloat16, device_map="cuda", use_kernels=False, attn_implementation="sdpa")
    proc = AutoProcessor.from_pretrained(MODEL)
    frames, times = sample(a.video, a.fps, a.start, a.end, a.max_pixels)
    msgs = [{"role": "user", "content": [{"type": "video"}, {"type": "text", "text": a.question}]}]
    prompt = proc.apply_chat_template(msgs, tokenize=False, add_generation_prompt=True, enable_thinking=False)
    meta = {"fps": a.fps, "total_num_frames": len(frames), "frames_indices": list(range(len(frames))), "duration": len(frames) / a.fps}
    inputs = proc(text=[prompt], videos=[np.stack(frames)], video_metadata=[meta], do_sample_frames=False, return_tensors="pt").to(model.device)
    print(f"[{len(frames)} frames {frames[0].shape[1]}x{frames[0].shape[0]} from {times[0]:.1f}s to {times[-1]:.1f}s]", file=sys.stderr)
    out = model.generate(**inputs, max_new_tokens=a.tokens, do_sample=False)
    text = proc.batch_decode(out[:, inputs["input_ids"].shape[1]:], skip_special_tokens=True)[0]
    sys.stdout.reconfigure(encoding="utf-8")
    print(text.strip())
    print(f"\n[{inputs['input_ids'].shape[1]} tokens in, {time.time() - t0:.0f}s, peak {torch.cuda.max_memory_allocated() / 2**30:.1f} GiB]", file=sys.stderr)

def sample(path, fps, start, end, max_pixels):
    """Decode frames at `fps` (seconds from the video start), scaled so width*height <= max_pixels (multiples of 32)."""
    frames, times, nxt = [], [], start or 0.0
    with av.open(path) as c:
        st = c.streams.video[0]
        for f in c.decode(st):
            t = float(f.pts * st.time_base)
            if end is not None and t > end:
                break
            if t + 1e-6 < nxt:
                continue
            w, h = f.width, f.height
            k = min(1.0, (max_pixels / (w * h)) ** 0.5)
            w2, h2 = max(32, int(w * k) // 32 * 32), max(32, int(h * k) // 32 * 32)
            frames.append(f.to_ndarray(format="rgb24", width=w2, height=h2))
            times.append(t)
            nxt += 1.0 / fps
    if len(frames) % 2:
        frames.append(frames[-1]); times.append(times[-1])  # temporal patch of 2
    return frames, times

if __name__ == "__main__":
    main()
