# GitHub Guide

**The repository has NOT been created by the author.** Follow these steps to create it yourselves.

- Suggested repository name: `school-escape-opengl`
- Suggested description: *Top-down 2D School Escape game made with C#, OpenTK and OpenGL 3.3 (Computer Graphics course project).*
- Suggested topics: `csharp`, `opengl`, `opentk`, `computer-graphics`, `dotnet`, `game`

## Option A – from Visual Studio Community
1. Create a free account at https://github.com and sign in to Visual Studio (*File → Account Settings*).
2. Open `SchoolEscape.sln`. Menu **Git → Create Git Repository…**
3. Choose **GitHub**, set the repository name (`school-escape-opengl`), description, and Private/Public (check what your course requires).
4. Click **Create and Push**. The included `.gitignore` already excludes `bin/`, `obj/` and `.vs/`.
5. Add teammates: on github.com open the repository → *Settings → Collaborators → Add people*.
6. Teammates: **Git → Clone Repository…**, work on a branch, commit often, **Git → Push**, then open a Pull Request.

## Option B – command line
```
cd SchoolEscape            (the folder that contains SchoolEscape.sln)
git init
git add .
git commit -m "Initial project import"
git branch -M main
git remote add origin https://github.com/<user>/school-escape-opengl.git
git push -u origin main
```

## Suggested commit plan
Commits must reflect work that people **really did**. If you import the finished project in one go, the history will be one commit; to show real collaboration, each member should commit their own changes. A sensible sequence (each line = one commit, written by whoever actually did the work):

1. `Add Visual Studio solution, .csproj (net8.0, OpenTK 4.8.2) and .gitignore`
2. `Create OpenTK window with OpenGL 3.3 Core context and letterbox resize`
3. `Add shader loader and basic vertex/fragment shaders`
4. `Add VAO/VBO renderer with DrawLine, DrawCircle, DrawEllipse and other primitives`
5. `Draw corridor floor and walls`
6. `Add lockers, desks, chairs, bins, plants and decorations`
7. `Add student and supervisor character drawings`
8. `Add exit door and ceiling fan`
9. `Add vertex colour attribute and gradients`
10. `Add model matrix (uModel) and Xf transformation helpers`
11. `Add running animation, fan rotation and reflection`
12. `Add keyboard input and player movement with deltaTime`
13. `Add obstacle and boundary collision`
14. `Add supervisor chase AI`
15. `Add sprint and stamina system with stamina bar`
16. `Add timer, game states and win/lose screens`
17. `Add restart with Space`
18. `Tune speeds / fix bugs after play-testing`
19. `Add README, report and documentation`

## Suggested contribution breakdown (suggestion only)
See `docs/TEAM_CONTRIBUTIONS.md`. Write down only what each member actually did; the GitHub "Contributors" and commit history can be used as evidence.
