import sys,asyncio
from playwright.async_api import async_playwright
async def main(src,dst,w):
    svg=open(src,encoding='utf-8').read()
    async with async_playwright() as p:
        b=await p.chromium.launch(); pg=await b.new_page(viewport={'width':w,'height':900})
        await pg.set_content(f"<html><body style='margin:0;background:white'><div id=d style='width:{w}px'>{svg}</div></body></html>")
        el=await pg.query_selector('svg'); await el.screenshot(path=dst); await b.close()
asyncio.run(main(sys.argv[1],sys.argv[2],int(sys.argv[3]) if len(sys.argv)>3 else 1500))
