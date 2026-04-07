#!/bin/bash
# Build script for Coherent POC

# Build for Linux
echo "Building for Linux..."
dotnet publish gateway -c Release -r linux-x64 --self-contained true -o ./dist/linux

# Build for Windows
echo "Building for Windows..."
dotnet publish gateway -c Release -r win-x64 --self-contained true -o ./dist/windows

# Output locations
echo "Builds completed:"
echo "Linux: ./dist/linux"
echo "Windows: ./dist/windows"