"""Ask Qwen3.5-4B about a video (runs on tower32 in C:\\vlm\\venv).

usage: python watch.py VIDEO "QUESTION" [--fps 2] [--max-pixels 230400] [--start S --end S] [--tokens 800]
The model sees the frames as a video (time-aware), not as separate images.
"""
import argparse, sys, time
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
    model = AutoModelForImageTextToText.from_pretrained(MODEL, dtype=torch.bfloat16, device_map="cuda")
    proc = AutoProcessor.from_pretrained(MODEL)
    video = {"type": "video", "video": a.video, "fps": a.fps, "max_pixels": a.max_pixels}
    if a.start is not None: video["video_start"] = a.start
    if a.end is not None: video["video_end"] = a.end
    msgs = [{"role": "user", "content": [video, {"type": "text", "text": a.question}]}]
    inputs = proc.apply_chat_template(msgs, tokenize=True, add_generation_prompt=True, return_dict=True, return_tensors="pt",
                                      enable_thinking=False).to(model.device)
    out = model.generate(**inputs, max_new_tokens=a.tokens, do_sample=False)
    text = proc.batch_decode(out[:, inputs["input_ids"].shape[1]:], skip_special_tokens=True)[0]
    sys.stdout.reconfigure(encoding="utf-8")
    print(text.strip())
    print(f"\n[{inputs['input_ids'].shape[1]} tokens in, {time.time() - t0:.0f}s, peak {torch.cuda.max_memory_allocated() / 2**30:.1f} GiB]", file=sys.stderr)

if __name__ == "__main__":
    main()
