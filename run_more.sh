for c in vfc-more-1212 wvc-more-1212 ivf-more-1212; do
  powershell -ExecutionPolicy Bypass -File tools/tvshow/tvshow.ps1 -Card tools/tvshow/cards/$c.json > ../gracious-wright-56e1dc/media_tmp/run_$c.log 2>&1
  echo "done $c" >> ../gracious-wright-56e1dc/media_tmp/run_more.status
done
