# Step 1: before the change (2026-12-28)

Code: commit 981a0df (the code of `main` at 73f0baf; the commit adds the plan alone).

Machine: AMD Ryzen 5 5600 6-Core Processor, 12 logical processors, 32 GiB, Windows 11 Pro (10.0.26300), Node v24.12.0, Docker 28.3.2. The two development containers of the project (database and RabbitMQ) were running, idle,
during the measurement; the API under measure used neither.

Command, from the root of the repository, in Git Bash:

```bash
docker build -t moto-rental-api:212-before MotorcycleRental
docker run -d --rm --name api-212 --cpus 0.25 --memory 512m -p 127.0.0.1:8212:8080 \
  -e RateLimit__PermitsPerMinute=0 -e "ConnectionStrings__DefaultConnection=Host=unused" moto-rental-api:212-before
node docs/issues/212-one-conversion/measure.mjs http://127.0.0.1:8212
docker stop api-212
```

The script sends the measure only after `/health` answers. Every answer was 400 with "Plate is required" alone.

## The rule, written in the plan before measuring

**Real:** for at least one of the two repeated bodies, in **each** of the three rounds, its median is **10 ms or more**
above the median of the ordinary body **and** 10 ms or more above the median of the control.

## Outcome

**Real**, by the unreadable body: its median is above the ordinary one by 109.6, 85.8 and 65.3 ms, and above the control by
109.2, 85.4 and 65.0 ms. No round was left out, so the run of 100 requests was not needed. The readable body does not pass
(1.2 to 1.6 ms above the control). The names that are not text, information only, are 15.0 to 15.5 ms above the control in
each round.

The times of the unreadable body fall in two groups (about 35 ms and about 110 ms), as a process held to a quarter of a
processor does when a request meets the end of its share; the median moves between rounds for that reason, and stays far above
the 10 ms. These are local numbers, never a result of NFR-16.

## Numbers

Requests of each body in a round: 30. Times in ms, from Server-Timing.

| Round | Body | Median | 95th percentile | Median - ordinary | Median - control |
|---|---|---|---|---|---|
| 1 | ordinary | 0.5 | 0.9 | 0.0 | -0.5 |
| 1 | control | 1.0 | 1.8 | 0.5 | 0.0 |
| 1 | readable | 2.6 | 8.6 | 2.1 | 1.6 |
| 1 | unreadable | 110.2 | 301.3 | 109.6 | 109.2 |
| 1 | notText | 16.5 | 183.8 | 16.0 | 15.5 |
| 2 | ordinary | 0.3 | 0.5 | 0.0 | -0.3 |
| 2 | control | 0.7 | 0.8 | 0.3 | 0.0 |
| 2 | readable | 1.9 | 2.6 | 1.6 | 1.2 |
| 2 | unreadable | 86.1 | 112.3 | 85.8 | 85.4 |
| 2 | notText | 15.6 | 19.7 | 15.3 | 15.0 |
| 3 | ordinary | 0.4 | 0.5 | 0.0 | -0.3 |
| 3 | control | 0.7 | 1.0 | 0.3 | 0.0 |
| 3 | readable | 1.9 | 3.2 | 1.6 | 1.2 |
| 3 | unreadable | 65.7 | 114.6 | 65.3 | 65.0 |
| 3 | notText | 15.8 | 18.8 | 15.4 | 15.1 |

Raw times, in the order sent:

```
round 1 ordinary: 0.616 0.764 0.699 0.877 0.7 0.672 0.687 0.716 0.946 0.9 0.605 0.687 0.566 0.478 0.499 84.469 0.58 0.39 0.431 0.371 0.372 0.392 0.346 0.343 0.368 0.342 0.348 0.343 0.412 0.36
round 1 control: 1.653 1.372 1.402 1.409 1.425 1.448 1.5 1.448 1.435 2.36 1.169 1.789 1.705 1.061 1.099 0.994 0.775 0.89 0.827 0.686 0.729 0.706 0.67 0.764 0.669 0.699 0.667 0.747 0.946 0.848
round 1 readable: 5.485 4.336 4.23 4.468 4.236 4.541 8.644 4.507 5.083 4.334 3.319 2.402 2.833 3.992 2.435 2.338 2.139 2.121 13.724 1.938 1.862 1.89 2.326 2.37 3.026 1.929 1.944 1.975 1.891 2.088
round 1 unreadable: 158.609 68.499 65.929 137.517 317.145 119.923 110.025 97.051 188.928 109.239 285.788 45.924 36.294 88.48 228.004 262.391 301.29 46.973 282.381 36.019 198.729 35.006 110.693 112.421 110.033 110.454 102.785 44.261 34.142 110.322
round 1 notText: 181.911 15.721 104.59 16.644 15.871 16.34 16.435 15.561 18.407 16.358 180.729 15.331 170.688 15.27 187.015 99.318 183.762 15.641 98.49 16.716 16.799 18.329 15.618 15.511 25.509 21.302 14.924 15.61 15.018 15.369
round 2 ordinary: 0.511 0.329 0.335 0.355 0.454 0.336 0.405 0.362 0.345 0.336 0.685 0.369 0.341 0.409 0.334 0.349 0.358 0.354 0.345 0.333 0.327 0.331 0.353 0.396 0.333 0.386 0.327 0.33 0.327 0.375
round 2 control: 0.675 0.692 0.668 0.671 0.726 0.767 0.82 0.669 0.713 0.674 0.663 0.662 0.727 0.703 0.739 0.682 0.723 0.675 0.694 0.664 0.724 0.666 0.692 0.675 0.671 1.141 0.73 0.684 0.675 0.688
round 2 readable: 1.859 1.92 2.363 2.107 2.034 1.887 1.862 2.642 1.87 1.929 2.12 2.447 1.92 1.878 1.895 1.893 2.778 1.903 1.882 1.938 1.856 2.077 1.962 1.877 1.867 2.21 1.952 1.904 1.945 1.875
round 2 unreadable: 111.102 35.923 100.63 33.876 108.74 106.995 35.195 106.434 105.794 58.692 36.669 86.056 109.987 98.723 112.278 103.723 33.902 34.634 86.149 38.09 36 103.102 37.448 33.594 109.829 114.091 35.473 86.069 32.981 98.256
round 2 notText: 15.399 14.907 15.188 19.683 14.844 15.586 15.166 15.054 14.757 16.402 14.866 20.72 16.244 15.871 15.866 14.792 15.39 17.589 15.527 15.706 15.913 15.345 16.118 18.713 14.856 15.135 16.523 16.608 19.479 16.796
round 3 ordinary: 0.345 0.382 0.459 0.334 0.323 0.338 0.387 0.497 0.468 0.384 0.354 0.389 0.359 0.359 0.348 0.361 0.341 0.331 0.346 0.428 0.343 0.335 0.359 0.371 0.337 0.377 0.371 0.383 0.361 0.348
round 3 control: 1.727 0.704 0.72 0.679 0.663 0.666 0.678 0.815 0.807 0.866 0.715 0.681 0.709 0.689 0.681 0.699 1.029 0.682 0.695 0.716 0.673 0.699 0.72 0.731 0.764 0.713 0.721 0.703 0.671 0.66
round 3 readable: 1.96 1.917 1.884 1.865 1.878 1.915 8.925 3.246 1.875 1.961 1.866 2.67 1.947 2.477 1.929 1.9 1.9 1.963 1.881 1.901 1.946 1.934 2.096 2.917 2.074 1.881 1.857 2.372 1.884 1.908
round 3 unreadable: 34.832 86.814 106.164 37.126 111.608 35.667 34.259 95.679 106.06 40.542 98.774 197.434 113.099 110.472 110.828 114.594 35.676 38.735 34.345 86.152 34.822 37.71 34.401 108.444 98.884 37.988 36.194 111.078 35.678 45.219
round 3 notText: 15.581 16.269 14.801 15.42 15.443 15.808 18.771 14.888 15.456 15.211 18.995 16.102 15.214 16.923 16.061 15.91 14.798 16.66 16.092 15.792 15.409 14.694 14.952 18.12 15.399 15.657 15.788 16.549 15.794 15.754
```
