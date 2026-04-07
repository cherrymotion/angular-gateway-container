# Build script for Coherent POC

# Build Angular app
Write-Host "Building Angular app..."
cd angular-app
npm ci
npx ng build --configuration=production --output-path=../gateway/wwwroot
cd ..

# Build for Linux
#Write-Host "Building for Linux..."
#dotnet publish gateway -c Release -r linux-x64 --self-contained -o ./dist/linux

# Build for Windows
Write-Host "Building for Windows..."
dotnet publish gateway -c Release -r win-x64 --self-contained -o ./dist/windows

# Output locations
Write-Host "Builds completed:"
Write-Host "Linux: ./dist/linux"
Write-Host "Windows: ./dist/windows"